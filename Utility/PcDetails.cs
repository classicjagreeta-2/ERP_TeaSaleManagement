using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Security;

namespace TeaSaleManagement.Utility
{
    /// <summary>
    /// Machine name, MAC address and motherboard UUID for the login log. A browser gives none of them to a web site,
    /// so the user may download a program from the Login page (Tools\HOSalesVerify): it posts them to
    /// Auth/PcDetails, gets an encrypted ticket back and opens Auth/Login?pc=ticket. It is optional. The Login page moves them to an encrypted cookie that LoginMachineLog reads.
    /// The server cannot verify what the program reports: use the values as a record, not as a security check.
    /// </summary>
    public class PcDetails
    {
        private const string CookieName = "ClassicERP_PcDetails";
        private const string TicketPurpose = "PcDetails.Ticket";
        private const string CookiePurpose = "PcDetails.Cookie";
        private const int TicketMinutes = 5;

        public string Name { get; private set; }
        public string Mac { get; private set; }
        /// <summary>Motherboard UUID, or blank when the PC has none.</summary>
        public string SystemId { get; private set; }
        /// <summary>When the PC program last sent the details (UTC).</summary>
        public DateTime ReadOn { get; private set; }

        /// <summary>Ticket for the PC program, or null when a value is missing or too long.</summary>
        public static string CreateTicket(string name, string mac, string id)
        {
            name = (name ?? "").Trim();
            mac = (mac ?? "").Trim();
            id = (id ?? "").Trim();
            if (name.Length == 0 || name.Length > 100 || mac.Length > 300 || id.Length > 50) return null;
            return Protect(new PcDetails { Name = name.Replace('\n', ' '), Mac = mac.Replace('\n', ' '), SystemId = id.Replace('\n', ' '), ReadOn = DateTime.UtcNow }, TicketPurpose);
        }

        /// <summary>Keeps the details of a valid, recent ticket in this browser.</summary>
        public static void Remember(HttpRequestBase request, HttpResponseBase response, string ticket)
        {
            var pc = Unprotect(ticket, TicketPurpose);
            if (pc == null || pc.ReadOn < DateTime.UtcNow.AddMinutes(-TicketMinutes)) return;
            response.Cookies.Set(new HttpCookie(CookieName, Protect(pc, CookiePurpose))
            {
                Expires = DateTime.Now.AddDays(400),
                HttpOnly = true,
                Secure = request.IsSecureConnection,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            });
        }

        /// <summary>The details kept in this browser, or null when the PC program was never used in it.</summary>
        public static PcDetails Read(HttpRequestBase request)
        {
            var cookie = request.Cookies[CookieName];
            return cookie == null ? null : Unprotect(cookie.Value, CookiePurpose);
        }

        /// <summary>
        /// Address of the program built for this server, or null when there is none or the user is not on Windows.
        /// The exe has the site address built in, so each server has its own folder: Content\downloads\host_port.
        /// </summary>
        public static string DownloadPath(HttpRequestBase request)
        {
            string host = request.Url.Host;
            if ((request.UserAgent ?? "").IndexOf("Windows NT", StringComparison.Ordinal) < 0) return null;
            if (!Regex.IsMatch(host, @"^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*$")) return null;
            string path = "~/Content/downloads/" + host + "_" + request.Url.Port + "/HOSalesVerify.exe";
            return File.Exists(request.MapPath(path)) ? path : null;
        }

        private static string Protect(PcDetails pc, string purpose)
        {
            string text = pc.ReadOn.Ticks.ToString(CultureInfo.InvariantCulture) + "\n" + pc.Name + "\n" + pc.Mac + "\n" + pc.SystemId;
            return HttpServerUtility.UrlTokenEncode(MachineKey.Protect(Encoding.UTF8.GetBytes(text), purpose));
        }

        private static PcDetails Unprotect(string value, string purpose)
        {
            if (string.IsNullOrEmpty(value)) return null;
            try
            {
                byte[] data = HttpServerUtility.UrlTokenDecode(value);
                if (data == null || data.Length == 0) return null;
                string[] parts = Encoding.UTF8.GetString(MachineKey.Unprotect(data, purpose)).Split(new[] { '\n' }, 4);
                return new PcDetails
                {
                    ReadOn = new DateTime(long.Parse(parts[0], CultureInfo.InvariantCulture), DateTimeKind.Utc),
                    Name = parts[1],
                    Mac = parts[2],
                    SystemId = parts[3]
                };
            }
            catch (CryptographicException) { return null; } // changed by hand, or the server's key changed
            catch (FormatException) { return null; }
        }
    }
}
