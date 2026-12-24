using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace HOSalesVerify
{
    /// <summary>
    /// Downloaded and run once by the user from the Login page ("Verify this computer"). With the user's consent it
    /// sends the computer name, MAC address and motherboard UUID to the site's Auth/PcDetails, then opens the Login
    /// page in the default browser (see Utility\PcDetails.cs of the web project). Installs and stores nothing.
    /// The site address is built in from site.txt.
    /// </summary>
    internal static class Program
    {
        private const string Title = "HO Sales - Verify this computer";

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Uri site = SiteAddress();

            string name = Environment.MachineName, mac = MacAddresses(), id = SystemId();
            var answer = MessageBox.Show(
                "To verify this computer, these details will be sent to the HO Sales ERP (" + site.Authority + ") and recorded when you sign in:\n\n" +
                "Computer name:  " + name + "\n" +
                "MAC address:  " + (mac.Length == 0 ? "not found" : mac) + "\n" +
                "Computer ID:  " + (id.Length == 0 ? "not found" : id) + "\n\n" +
                "Do you agree?",
                Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            string ticket = GetTicket(new Uri(site, "Auth/PcDetails"), name, mac, id);
            if (ticket == null)
            {
                MessageBox.Show("The HO Sales ERP could not be reached, so this computer is not verified.\n\n" +
                    "You can still sign in, and run this program again later.", Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Process.Start(new ProcessStartInfo(new Uri(site, "Auth/Login").AbsoluteUri + "?pc=" + ticket) { UseShellExecute = true });
        }

        private static Uri SiteAddress()
        {
            using (var stream = typeof(Program).Assembly.GetManifestResourceStream("site.txt"))
            using (var reader = new StreamReader(stream))
                return new Uri(reader.ReadToEnd().Trim().TrimEnd('/') + "/");
        }

        /// <summary>The motherboard UUID: one per computer, kept when Windows is reinstalled. Blank when the maker left it empty.</summary>
        private static string SystemId()
        {
            try
            {
                using (var search = new ManagementObjectSearcher("SELECT UUID FROM Win32_ComputerSystemProduct"))
                using (var found = search.Get())
                    foreach (ManagementBaseObject item in found)
                    {
                        Guid id;
                        if (Guid.TryParse(item["UUID"] as string, out id) && IsRealId(id)) return id.ToString("D").ToUpperInvariant();
                    }
            }
            catch (ManagementException) { }
            catch (System.Runtime.InteropServices.COMException) { }
            return "";
        }

        private static bool IsRealId(Guid id)
        {
            // Dummy values: one repeated digit (all 0 / all F), and the sample value many unbranded boards carry.
            return id.ToString("N").Distinct().Count() > 1 && id != new Guid("03000200-0400-0500-0006-000700080009");
        }

        private static string GetTicket(Uri address, string name, string mac, string id)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var client = new ShortTimeoutClient())
                {
                    var form = new NameValueCollection { { "name", name }, { "mac", mac }, { "id", id } };
                    string ticket = Encoding.UTF8.GetString(client.UploadValues(address, form)).Trim();
                    return Regex.IsMatch(ticket, "^[A-Za-z0-9_-]{1,1500}$") ? ticket : null;
                }
            }
            catch (WebException) { return null; }
        }

        /// <summary>The factory MAC address of every real network card; no virtual, VPN or Bluetooth ones.</summary>
        private static string MacAddresses()
        {
            var found = new List<string>();
            try
            {
                using (var search = new ManagementObjectSearcher(@"root\StandardCimv2",
                    "SELECT PermanentAddress, NdisPhysicalMedium FROM MSFT_NetAdapter WHERE HardwareInterface = TRUE AND Virtual = FALSE"))
                using (var cards = search.Get())
                    foreach (ManagementBaseObject card in cards)
                        if (Convert.ToInt32(card["NdisPhysicalMedium"] ?? 0) != 10) // 10 = Bluetooth
                            found.Add(card["PermanentAddress"] as string);
            }
            catch (ManagementException) { }
            catch (System.Runtime.InteropServices.COMException) { }

            if (!found.Any(IsMac)) // the query above is not available: the addresses Windows uses now
                found = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    .Select(n => n.GetPhysicalAddress().ToString()).ToList();

            return string.Join(",", found.Where(IsMac).Distinct().OrderBy(m => m, StringComparer.Ordinal).Take(10)
                .Select(m => Regex.Replace(m.ToUpperInvariant(), "(..)(?!$)", "$1-")));
        }

        private static bool IsMac(string mac)
        {
            return mac != null && Regex.IsMatch(mac, "^[0-9A-Fa-f]{12}$") && mac.Trim('0').Length > 0;
        }

        private class ShortTimeoutClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                var request = base.GetWebRequest(address);
                request.Timeout = 15000;
                return request;
            }
        }
    }
}
