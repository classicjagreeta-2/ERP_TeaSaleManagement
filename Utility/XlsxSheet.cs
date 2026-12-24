using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace TeaSaleManagement.Utility
{
    /// <summary>
    /// Reads one sheet of an .xlsx workbook with System.IO.Compression + XML (no Excel library -- the project takes
    /// every assembly from packages\, and none reads Excel). First row = headings (VB "Excel 8.0;HDR=YES").
    /// A cell is returned as text; a number in a column whose heading holds "DATE" or ends with "DT" is an Excel date
    /// serial and comes back as dd/MM/yyyy (with HH:mm when it has a time). Same reader as ERP_WarehouseManagement's
    /// Catalogue Upload, made generic.
    /// </summary>
    public static class XlsxSheet
    {
        public sealed class SheetException : Exception { public SheetException(string m) : base(m) { } }

        public sealed class Row
        {
            public int RowNo;
            /// <summary>Heading key (upper case, anything not A-Z / 0-9 as '_') -> text.</summary>
            public Dictionary<string, string> Cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            /// <summary>Texts by column position (0 = column A), up to the last heading.</summary>
            public List<string> Cols = new List<string>();
        }

        public sealed class Sheet
        {
            public string Name = "";
            public List<string> Headings = new List<string>();
            public List<Row> Rows = new List<Row>();
        }

        public const int MaxRows = 5000;
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";

        public static string HeadingKey(string s) => Regex.Replace((s ?? "").Trim().ToUpperInvariant(), "[^A-Z0-9]+", "_").Trim('_');

        private static XDocument LoadXml(ZipArchive zip, string path)
        {
            var entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/').TrimStart('/'), path, StringComparison.OrdinalIgnoreCase));
            if (entry == null) return null;
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using (var s = entry.Open())
            using (var reader = XmlReader.Create(s, settings))
                return XDocument.Load(reader);
        }

        private static int ColumnIndex(string cellRef)
        {
            int n = 0;
            foreach (char ch in cellRef ?? "")
            {
                if (ch >= 'A' && ch <= 'Z') n = n * 26 + (ch - 'A' + 1);
                else if (ch >= 'a' && ch <= 'z') n = n * 26 + (ch - 'a' + 1);
                else break;
            }
            return n - 1;
        }

        private static string StringItemText(XElement si)
        {
            if (si == null) return "";
            var sb = new StringBuilder();
            foreach (var t in si.Descendants(Main + "t"))
            {
                if (t.Ancestors(Main + "rPh").Any()) continue;
                sb.Append(t.Value);
            }
            return sb.ToString();
        }

        private static string NumberText(string raw)
        {
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return (raw ?? "").Trim();
            return Math.Round(d, 8).ToString("0.########", CultureInfo.InvariantCulture);
        }

        private static bool IsDateHeading(string key) => key.Contains("DATE") || key.EndsWith("DT") || key.EndsWith("_DT");

        /// <summary>The sheet named <paramref name="sheetName"/> (else the first sheet).</summary>
        public static Sheet Read(byte[] bytes, string sheetName)
        {
            if (bytes.Length >= 8 && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0)
                throw new SheetException("This is an old Excel 97-2003 (.xls) file, which cannot be read here. Open it in Excel, use Save As > Excel Workbook (*.xlsx) and upload that file.");
            if (bytes.Length < 4 || bytes[0] != (byte)'P' || bytes[1] != (byte)'K')
                throw new SheetException("The file is not an Excel workbook. Select an .xlsx file (Excel Workbook).");

            using (var ms = new MemoryStream(bytes, false))
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                var workbook = LoadXml(zip, "xl/workbook.xml") ?? throw new SheetException("The file is not an Excel workbook. Select an .xlsx file (Excel Workbook).");
                var sheets = workbook.Root.Descendants(Main + "sheet").ToList();
                if (sheets.Count == 0) throw new SheetException("The workbook has no sheet.");
                var sheet = sheets.FirstOrDefault(s => string.Equals(((string)s.Attribute("name") ?? "").Trim(), sheetName ?? "", StringComparison.OrdinalIgnoreCase));
                if (sheet == null)
                {
                    if (!string.IsNullOrEmpty(sheetName) && !sheetName.Equals("Sheet1", StringComparison.OrdinalIgnoreCase))
                        throw new SheetException($"The workbook has no sheet named \"{sheetName}\".");
                    sheet = sheets[0];
                }
                string relId = (string)sheet.Attribute(Rel + "id");
                string sheetPath = null;
                var rels = LoadXml(zip, "xl/_rels/workbook.xml.rels");
                if (rels != null && relId != null)
                {
                    var rel = rels.Root.Elements(PkgRel + "Relationship").FirstOrDefault(x => (string)x.Attribute("Id") == relId);
                    var target = rel == null ? null : (string)rel.Attribute("Target");
                    if (!string.IsNullOrEmpty(target)) sheetPath = target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;
                }
                var sheetXml = LoadXml(zip, sheetPath ?? "xl/worksheets/sheet1.xml") ?? throw new SheetException("The sheet of the workbook could not be found.");
                var shared = new List<string>();
                var sst = LoadXml(zip, "xl/sharedStrings.xml");
                if (sst != null) shared.AddRange(sst.Root.Elements(Main + "si").Select(StringItemText));

                var table = new List<(int RowNo, Dictionary<int, (string Text, bool Numeric)> Cells)>();
                int rowNo = 0;
                foreach (var row in sheetXml.Root.Descendants(Main + "sheetData").Elements(Main + "row"))
                {
                    rowNo = int.TryParse((string)row.Attribute("r"), out var r) ? r : rowNo + 1;
                    var cells = new Dictionary<int, (string, bool)>();
                    int next = 0;
                    foreach (var c in row.Elements(Main + "c"))
                    {
                        string cref = (string)c.Attribute("r");
                        int col = string.IsNullOrEmpty(cref) ? next : ColumnIndex(cref);
                        next = col + 1;
                        string type = (string)c.Attribute("t") ?? "n";
                        string v = (string)c.Element(Main + "v");
                        string text; bool numeric = false;
                        switch (type)
                        {
                            case "s": text = int.TryParse(v, out var si) && si >= 0 && si < shared.Count ? shared[si] : ""; break;
                            case "inlineStr": text = StringItemText(c.Element(Main + "is")); break;
                            case "str": text = v ?? ""; break;
                            case "b": text = v == "1" ? "TRUE" : "FALSE"; break;
                            case "e": text = ""; break;
                            case "d": text = v ?? ""; break;
                            default: text = string.IsNullOrWhiteSpace(v) ? "" : NumberText(v); numeric = text != ""; break;
                        }
                        text = (text ?? "").Trim();
                        if (col >= 0 && text != "") cells[col] = (text, numeric);
                    }
                    if (cells.Count > 0) table.Add((rowNo, cells));
                    if (table.Count > MaxRows + 1) throw new SheetException($"The sheet has more than {MaxRows} rows; split the file.");
                }
                if (table.Count == 0) throw new SheetException("The sheet is empty.");

                var result = new Sheet { Name = (string)sheet.Attribute("name") ?? "" };
                int last = table[0].Cells.Keys.Max();
                var keys = new string[last + 1];
                for (int i = 0; i <= last; i++)
                {
                    var h = table[0].Cells.TryGetValue(i, out var cell) ? cell.Text : "";
                    result.Headings.Add(h);
                    keys[i] = HeadingKey(h);
                }
                for (int i = 1; i < table.Count; i++)
                {
                    var row = new Row { RowNo = table[i].RowNo };
                    for (int col = 0; col <= last; col++)
                    {
                        string text = "";
                        if (table[i].Cells.TryGetValue(col, out var cell))
                        {
                            text = cell.Text;
                            if (cell.Numeric && IsDateHeading(keys[col]) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial > 0 && serial < 2958466)
                            {
                                var dt = DateTime.FromOADate(serial);
                                text = dt.TimeOfDay.TotalMinutes >= 1 ? dt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : dt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                            }
                        }
                        row.Cols.Add(text);
                        if (keys[col] != "" && !row.Cells.ContainsKey(keys[col])) row.Cells[keys[col]] = text;
                    }
                    result.Rows.Add(row);
                }
                return result;
            }
        }
    }
}
