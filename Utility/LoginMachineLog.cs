using System;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using NLog;

namespace TeaSaleManagement.Utility
{
    /// <summary>
    /// Writes one line per successful login (made with the user's consent) to Log\Login-yyyy-MM-dd.log
    /// (logger "LoginMachine" in NLog.config).
    /// PcId is the unique one: a random id kept in a long-lived cookie, so it belongs to one browser profile on
    /// one PC. Clearing the cookies or using another browser gives a new id (PcIdNew=Yes).
    /// MachineId is only a hash of the details the browser reports: two PCs of the same model can share it,
    /// and another browser or monitor changes it.
    /// PCName / MAC / SystemId come from the optional verify program (see PcDetails).
    /// </summary>
    public static class LoginMachineLog
    {
        private const int MaxLength = 500;
        private const string PcCookie = "ClassicERP_PcId";

        public static void Write(HttpRequestBase request, HttpResponseBase response, string userName, string machineInfo)
        {
            var logger = LogManager.GetLogger("LoginMachine");
            try
            {
                string info = Clean(machineInfo);
                bool isNewPc;
                string pcId = PcId(request, response, out isNewPc);
                var pc = PcDetails.Read(request); // null = the user never ran the verify program in this browser
                logger.Info(string.Join(" | ",
                    "User=" + Clean(userName),
                    "Consent=Yes",
                    "PCName=" + (pc == null ? "Not verified" : Clean(pc.Name)),
                    "MAC=" + (pc == null ? "Not verified" : Clean(pc.Mac)),
                    "SystemId=" + (pc == null ? "Not verified" : Clean(pc.SystemId)),
                    "VerifiedOn=" + (pc == null ? "" : pc.ReadOn.ToLocalTime().ToString("yyyy-MM-dd HH:mm")),
                    "PcId=" + pcId,
                    "PcIdNew=" + (isNewPc ? "Yes" : "No"),
                    "MachineId=" + MachineId(info),
                    "IP=" + Clean(request.UserHostAddress),
                    // Sent by a proxy / load balancer if there is one; the client can fake it.
                    "ForwardedFor=" + Clean(request.Headers["X-Forwarded-For"]),
                    info,
                    "Browser=" + Clean(request.UserAgent)));
            }
            catch (Exception ex)
            {
                // A logging problem must not stop a valid login.
                logger.Error(ex, "Login machine log failed");
            }
        }

        private static string PcId(HttpRequestBase request, HttpResponseBase response, out bool isNew)
        {
            var sent = request.Cookies[PcCookie];
            Guid id;
            isNew = sent == null || !Guid.TryParseExact(sent.Value, "N", out id);
            if (isNew) id = Guid.NewGuid();
            else id = Guid.ParseExact(sent.Value, "N");

            // Written again at every login: browsers keep a cookie for about 400 days at most.
            response.Cookies.Set(new HttpCookie(PcCookie, id.ToString("N"))
            {
                Expires = DateTime.Now.AddDays(400),
                HttpOnly = true,
                Secure = request.IsSecureConnection,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            });
            return id.ToString("N").ToUpperInvariant();
        }

        private static string MachineId(string info)
        {
            if (info.Length == 0) return "Unknown";
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(info));
                return BitConverter.ToString(hash, 0, 8).Replace("-", "");
            }
        }

        // One line per login: no line breaks or extra separators from the client.
        private static string Clean(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            var sb = new StringBuilder();
            foreach (char c in value.Trim())
            {
                if (sb.Length >= MaxLength) break;
                sb.Append(char.IsControl(c) || c == '\u2028' || c == '\u2029' ? ' ' : c == '|' ? '/' : c);
            }
            return sb.ToString();
        }
    }
}
