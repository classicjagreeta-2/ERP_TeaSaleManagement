using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using TeaSaleManagement.Models;
using TeaSaleManagement.Models.PT;
using TeaSaleManagement.Utility;
using static TeaSaleManagement.Helpers;

namespace TeaSaleManagement.Controllers
{
    /// <summary>
    /// HS root menu "House Keeping" (VB HO Sales "5. House Keeping", forms in HOFORMS1.zip). Each menu row is a thin
    /// subclass (its own VBMENU_DONE.CONTROLLER = AEDV row); the work is done by the API (ClassicERPCoreAPI
    /// Controllers\TeaSale\HouseKeeping), whose header comments list the VB rules kept and the deviations.
    /// Rights: opening the screen and every read-only step ("Show", "Check", "Preview") need the View right; a step
    /// that writes ("Post", "Transfer", "Upload", "Generate") needs the Add right -- re-checked here on every call,
    /// whatever the page sends.
    /// </summary>
    [SessionRequired]
    public abstract class HoHouseKeepingControllerBase : Controller
    {
        protected abstract string Screen { get; }
        protected abstract string Api { get; }
        protected abstract string Title { get; }
        protected abstract string ViewName { get; }
        protected virtual string Subtitle => "";
        protected virtual string Icon => "fa-cogs";
        /// <summary>API GET actions the page may call through <see cref="Lookup"/>.</summary>
        protected virtual string[] Lookups => new string[0];
        /// <summary>API POST actions the page may call through <see cref="Call"/>; a body with POST / SEND = true needs the Add right.</summary>
        protected virtual string[] Calls => new string[0];
        /// <summary>Extra values for the view (e.g. the E-Invoice tag).</summary>
        protected virtual void Prepare() { }

        protected AEDV Permission => AEDV.ForScreen((List<AEDV>)Session["User_AEDV"], Screen);
        protected bool CanView => Permission?.View ?? false;
        protected bool CanAdd => Permission?.Add ?? false;
        protected static string E(string s) => Uri.EscapeDataString(s ?? "");

        protected ActionResult JsonExact(object data) => Content(JsonConvert.SerializeObject(data), "application/json");

        protected ActionResult ApiResult<T>(ResponseApiModel<T> r)
        {
            if (!r.IsSuccessStatusCode)
            {
                bool auth = string.Equals(r.StatusCode, HttpStatusCode.Unauthorized.ToString(), StringComparison.OrdinalIgnoreCase);
                return JsonExact(new
                {
                    success = false,
                    sessionExpired = auth,
                    message = auth ? "Your session has expired. Please log in again." : !string.IsNullOrEmpty(r.Message) ? r.Message : "The request failed (" + r.StatusCode + ")."
                });
            }
            return JsonExact(new { success = true, data = r.Data });
        }

        /// <summary>Posts JSON text to the API; a posting of a long period may take minutes.</summary>
        protected async Task<ActionResult> PostToApi(string what, string json)
        {
            try { return ApiResult(await Services.PostJsonAsync<JToken>(Api + what, json, TimeSpan.FromMinutes(15))); }
            catch (TaskCanceledException)
            {
                return JsonExact(new { success = false, message = "No answer from the server after 15 minutes. It is not known whether the run finished: Check again before posting." });
            }
        }

        public virtual async Task<ActionResult> Index()
        {
            if (!CanView)
            {
                TempData["toastrError"] = "You do not have permission to open " + Title + ".";
                return RedirectToAction("Index", "Menu");
            }
            ViewBag.Permission = Permission;
            ViewBag.Title = Title;
            ViewBag.Subtitle = Subtitle;
            ViewBag.Icon = Icon;
            ViewBag.Screen = Screen;
            ViewBag.FyFrom = ""; ViewBag.FyTo = ""; ViewBag.Today = DateTime.Today.ToString("dd/MM/yyyy"); ViewBag.Loca = "";
            var ctx = await Services.GetAsync<JObject>(Api + "GetContext");
            if (ctx.IsSuccessStatusCode && ctx.Data != null)
            {
                ViewBag.FyFrom = (string)ctx.Data["FY_START"] ?? "";
                ViewBag.FyTo = (string)ctx.Data["FY_END"] ?? "";
                ViewBag.Today = (string)ctx.Data["TODAY"] ?? ViewBag.Today;
                ViewBag.Loca = (string)ctx.Data["LOCA"] ?? "";
            }
            else TempData["toastrError"] = string.IsNullOrEmpty(ctx.Message) ? "Unable to read the financial year." : ctx.Message;
            var units = await Services.GetAsync<List<UnitOption>>(Api + "GetUnitsForUser");
            ViewBag.UnitList = (units.IsSuccessStatusCode ? units.Data : null) ?? new List<UnitOption>();
            Prepare();
            return View(ViewName);
        }

        /// <summary>A picker list of the API (one of <see cref="Lookups"/>); the query string is passed on.</summary>
        public async Task<ActionResult> Lookup(string what)
        {
            if (!CanView) return JsonExact(new { success = false, message = "You do not have permission to open " + Title + "." });
            if (string.IsNullOrEmpty(what) || !Lookups.Contains(what, StringComparer.OrdinalIgnoreCase))
                return JsonExact(new { success = false, message = "Unknown list." });
            // jquery.inputpicker sends the typed text as "q"; the API actions take it as "search".
            var qs = string.Join("&", Request.QueryString.AllKeys
                .Where(k => k != null && !k.Equals("what", StringComparison.OrdinalIgnoreCase) && k != "_" && k != "limit" && k != "p"
                            && k != "fieldValue" && k != "fieldText" && k != "value")
                .Select(k => (k == "q" ? "search" : E(k)) + "=" + E(Request.QueryString[k])));
            var r = await Services.GetAsync<JToken>(Api + what + (qs == "" ? "" : "?" + qs));
            if (!r.IsSuccessStatusCode) return ApiResult(r);
            // jquery.inputpicker reads { data, count } directly.
            return Content(r.Data?.ToString(Formatting.None) ?? "{\"data\":[],\"count\":0}", "application/json");
        }

        /// <summary>Forwards a JSON body to one of the API's <see cref="Calls"/>.</summary>
        [HttpPost]
        public async Task<ActionResult> Call(string what)
        {
            if (!CanView) return JsonExact(new { success = false, message = "You do not have permission to open " + Title + "." });
            if (string.IsNullOrEmpty(what) || !Calls.Contains(what, StringComparer.OrdinalIgnoreCase))
                return JsonExact(new { success = false, message = "Unknown action." });
            JObject body;
            try
            {
                Request.InputStream.Position = 0;
                using (var sr = new StreamReader(Request.InputStream))
                    body = JObject.Parse(sr.ReadToEnd());
            }
            catch (Exception ex) { return JsonExact(new { success = false, message = "Invalid request: " + ex.Message }); }
            bool writes = (bool?)body["POST"] == true || (bool?)body["SEND"] == true;
            if (writes && !CanAdd) return JsonExact(new { success = false, message = "You do not have the Add right on " + Title + "; only the check is allowed." });
            return await PostToApi(what, body.ToString(Formatting.None));
        }
    }

    // ---- the menu rows -----------------------------------------------------------------------------
    public class HoInvoiceRecoController : HoHouseKeepingControllerBase
    {
        protected override string Screen => "HoInvoiceReco";
        protected override string Api => "/api/HoInvoiceReco/";
        protected override string Title => "Invoice Reco.";
        protected override string Subtitle => "Re-transfer the sales invoices (1SB / auction) of a period to Finance";
        protected override string Icon => "fa-refresh";
        protected override string ViewName => "~/Views/HouseKeeping/Reco.cshtml";
        protected override string[] Calls => new[] { "Run" };
    }

    public class HoCostCentreRecoController : HoHouseKeepingControllerBase
    {
        protected override string Screen => "HoCostCentreReco";
        protected override string Api => "/api/HoCostCentreReco/";
        protected override string Title => "Cost Centre Accounting";
        protected override string Subtitle => "Re-transfer the inter-unit transfer invoices of a period to Finance";
        protected override string Icon => "fa-sitemap";
        protected override string ViewName => "~/Views/HouseKeeping/Reco.cshtml";
        protected override string[] Calls => new[] { "Run" };
    }

    public class HoBrokerageRecoController : HoHouseKeepingControllerBase
    {
        protected override string Screen => "HoBrokerageReco";
        protected override string Api => "/api/HoBrokerageReco/";
        protected override string Title => "Brokerage Bill Reco.";
        protected override string Subtitle => "Re-transfer the brokerage and tea board bills of a period to Finance (MB vouchers)";
        protected override string Icon => "fa-handshake-o";
        protected override string ViewName => "~/Views/HouseKeeping/Reco.cshtml";
        protected override string[] Calls => new[] { "Run" };
    }

    public class HoGardenUgaiTransferController : HoHouseKeepingControllerBase
    {
        protected override string Screen => "HoGardenUgaiTransfer";
        protected override string Api => "/api/HoGardenUgaiTransfer/";
        protected override string Title => "Garden Ugai Transfer";
        protected override string Subtitle => "Book a garden's invoices / credit notes in the HO accounts (JA journals)";
        protected override string Icon => "fa-exchange";
        protected override string ViewName => "~/Views/HouseKeeping/GardenUgaiTransfer.cshtml";
        protected override string[] Lookups => new[] { "GetGardens", "GetPartyTypes", "GetDestinations", "GetAccounts", "GetRefs", "GetBrokers" };
        protected override string[] Calls => new[] { "List", "Transfer" };
    }

    public class HoExportPostingController : HoHouseKeepingControllerBase
    {
        protected override string Screen => "HoExportPosting";
        protected override string Api => "/api/HoExportPosting/";
        protected override string Title => "A/C Posting for Export Sales (ST)";
        protected override string Subtitle => "Post the export invoices (sale type 5SK) to Finance on the Bill of Lading date";
        protected override string Icon => "fa-ship";
        protected override string ViewName => "~/Views/HouseKeeping/ExportPosting.cshtml";
        protected override string[] Lookups => new[] { "GetParties" };
        protected override string[] Calls => new[] { "List", "Post" };
        protected override void Prepare() { ViewBag.ExpType = "5SK"; }
    }

    public abstract class HoEInvoiceControllerBase : HoHouseKeepingControllerBase
    {
        protected abstract string Tag { get; }
        protected override string Api => "/api/HoEInvoice/";
        protected override string Icon => "fa-qrcode";
        protected override string ViewName => "~/Views/HouseKeeping/EInvoice.cshtml";
        protected override string[] Calls => new[] { "PendingList", "Generate" };
        protected override void Prepare() { ViewBag.Tag = Tag; }
    }

    public class HoEInvoiceController : HoEInvoiceControllerBase
    {
        protected override string Screen => "HoEInvoice";
        protected override string Tag => "S";
        protected override string Title => "E-Invoice Generation";
        protected override string Subtitle => "Generate the IRN of sales invoices, credit / debit notes and other invoices";
    }

    public class HoEInvoiceAuctionController : HoEInvoiceControllerBase
    {
        protected override string Screen => "HoEInvoiceAuction";
        protected override string Tag => "A";
        protected override string Title => "E-Invoice Generation for Auction";
        protected override string Subtitle => "Generate the IRN of the auctioneers' invoices (T_AUCTION_EINVOICE)";
    }

    public class HoEInvoiceExportController : HoEInvoiceControllerBase
    {
        protected override string Screen => "HoEInvoiceExport";
        protected override string Tag => "E";
        protected override string Title => "E-Invoice Generation for Export";
        protected override string Subtitle => "Generate the IRN of export invoices (sale type 5)";
    }

    /// <summary>The two upload screens: the page posts the .xlsx file here, the sheet is read here and its rows go to the API.</summary>
    public abstract class HoUploadControllerBase : HoHouseKeepingControllerBase
    {
        protected override string ViewName => "~/Views/HouseKeeping/Upload.cshtml";
        protected override string[] Lookups => new[] { "GetBank" };
        protected abstract string SheetFor(string mode);
        protected const int MaxFileBytes = 8 * 1024 * 1024;

        [HttpPost]
        public async Task<ActionResult> Upload(HttpPostedFileBase file, string mode = "", string bankCode = "", bool post = false)
        {
            if (!CanView) return JsonExact(new { success = false, message = "You do not have permission to open " + Title + "." });
            if (post && !CanAdd) return JsonExact(new { success = false, message = "You do not have the Add right on " + Title + "; only the check is allowed." });
            if (file == null || file.ContentLength == 0) return JsonExact(new { success = false, message = "Select the Excel file to upload." });
            if (file.ContentLength > MaxFileBytes) return JsonExact(new { success = false, message = "The file is larger than 8 MB." });
            XlsxSheet.Sheet sheet;
            try
            {
                byte[] bytes;
                using (var ms = new MemoryStream()) { file.InputStream.Position = 0; file.InputStream.CopyTo(ms); bytes = ms.ToArray(); }
                sheet = XlsxSheet.Read(bytes, SheetFor(mode));
            }
            catch (XlsxSheet.SheetException ex) { return JsonExact(new { success = false, message = ex.Message }); }
            catch (Exception ex) { return JsonExact(new { success = false, message = "The file could not be read as an Excel (.xlsx) workbook: " + ex.Message }); }
            var body = new
            {
                MODE = (mode ?? "").Trim().ToUpperInvariant(),
                BANK_CODE = (bankCode ?? "").Trim().ToUpperInvariant(),
                POST = post,
                FIRST_HEADING = sheet.Headings.FirstOrDefault() ?? "",
                ROWS = sheet.Rows.Select(r => new { ROWNO = r.RowNo, CELLS = r.Cells, COLS = r.Cols }).ToList()
            };
            return await PostToApi("Upload", JsonConvert.SerializeObject(body));
        }
    }

    public class HoBankTxnUploadController : HoUploadControllerBase
    {
        protected override string Screen => "HoBankTxnUpload";
        protected override string Api => "/api/HoBankTxnUpload/";
        protected override string Title => "Bank Transaction Upload";
        protected override string Subtitle => "CMS bank receipts (CM vouchers) from the bank's Excel statement";
        protected override string Icon => "fa-university";
        // VB: Transfer reads "Sheet2", the other two "Sheet1".
        protected override string SheetFor(string mode) => (mode ?? "").Trim().ToUpperInvariant() == "T" ? "Sheet2" : "Sheet1";
        protected override void Prepare() { ViewBag.Kind = "BANK"; }
    }

    public class HoAuctionPaymentUploadController : HoUploadControllerBase
    {
        protected override string Screen => "HoAuctionPaymentUpload";
        protected override string Api => "/api/HoAuctionPaymentUpload/";
        protected override string Title => "Payment Upload From Auction";
        protected override string Subtitle => "Match the auction organiser's payment file (Tea Board / Tea Forge) to the bank receipts and invoices";
        protected override string Icon => "fa-gavel";
        protected override string SheetFor(string mode) => "Sheet1";
        protected override void Prepare() { ViewBag.Kind = "AUCTION"; }
    }
}
