using TeaSaleManagement.Controllers;
using TeaSaleManagement.Utility;
using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Helpers;
using System.Web.UI.WebControls;
using System.Xml.Linq;

namespace TeaSaleManagement.Models
{

    public static class Services
    {

        private static HttpClient _client { get; set; }
        private static string _userName = null;
        private static string _token = null;
        private static string _dbName = null;
        private static string _baseDomain = null;
        private static string _dbType = null;
        static Services()
        {
            _baseDomain = ConfigurationManager.AppSettings["SubDomain"];
            _dbType = ConfigurationManager.AppSettings["DatabaseType"];
            _client = new HttpClient();
            //{
            //    Timeout = TimeSpan.FromSeconds(30)
            //};
            _client.BaseAddress = new Uri(ConfigurationManager.AppSettings["BaseApiUrl"]);
            _client.DefaultRequestHeaders.Accept.Clear();
            _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }


        // One HttpClient per call (the connection pool is shared through _handler). The headers set on a
        // client are per user - a single shared client had them cleared and overwritten by concurrent
        // requests, so a call could go out with another user's token / database, or none (401 -> login page).
        private static readonly HttpClientHandler _handler = new HttpClientHandler();

        private static HttpClient NewClient()
        {
            var client = new HttpClient(_handler, false);
            client.BaseAddress = _client.BaseAddress;
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return client;
        }

        public static Task<ResponseApiModel<TData>> PostAsync<TData>(string url, object model, Type type = null) =>
            PostContentAsync<TData>(url, JsonContent.Create(model), null);

        // A body that already is JSON text (a Newtonsoft JObject cannot go through JsonContent.Create, which writes it as
        // empty arrays) and / or a call that may run longer than HttpClient's 100 seconds (House Keeping postings).
        public static Task<ResponseApiModel<TData>> PostJsonAsync<TData>(string url, string json, TimeSpan timeout) =>
            PostContentAsync<TData>(url, new StringContent(json ?? "{}", System.Text.Encoding.UTF8, "application/json"), timeout);

        private static async Task<ResponseApiModel<TData>> PostContentAsync<TData>(string url, HttpContent content, TimeSpan? timeout)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();
            var _client = NewClient();
            if (timeout.HasValue) _client.Timeout = timeout.Value;
            _client.DefaultRequestHeaders.Add("x-module", "PacketTea");
            _client.DefaultRequestHeaders.Add("x-docyear", Utility.SessionHelper.GetUser().DocYear);

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))// Utility.SessionHelper.GetUser().getToken
            {
                _client.DefaultRequestHeaders.Add("Authorization", "Bearer " + Utility.SessionHelper.GetUser().getToken);// Utility.SessionHelper.GetUser().getToken
            }
            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getDbName))// Utility.SessionHelper.GetUser().getDbName
            {
                _client.DefaultRequestHeaders.Add("x-database", Utility.SessionHelper.GetUser().getDbName);// Utility.SessionHelper.GetUser().getDbName
            }
            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }
            if (!String.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }
            var rest = await _client.PostAsync(url, content);
            tdata = await ReadAsString<TData>(rest);
            return tdata;
        }

        public static async Task<ResponseApiModel<TData>> GetAsync<TData>(string url)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();
            var _client = NewClient();
            _client.DefaultRequestHeaders.Add("x-module", "PacketTea");
            _client.DefaultRequestHeaders.Add("x-docyear", Utility.SessionHelper.GetUser().DocYear);
            //_client.DefaultRequestHeaders.Add("x-username", Utility.SessionHelper.GetUser().getUserName ?? "");// Utility.SessionHelper.GetUser().getUserName

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))// Utility.SessionHelper.GetUser().getToken
            {
                _client.DefaultRequestHeaders.Add("Authorization", "Bearer " + Utility.SessionHelper.GetUser().getToken);//  Utility.SessionHelper.GetUser().getToken
            }
            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getDbName))// Utility.SessionHelper.GetUser().getDbName
            {
                _client.DefaultRequestHeaders.Add("x-database", Utility.SessionHelper.GetUser().getDbName);// Utility.SessionHelper.GetUser().getDbName
            }
            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }
            if (!String.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }
            var rest = await _client.GetAsync(url);
            var response = await rest.Content.ReadAsStringAsync();
            System.Diagnostics.Debug.WriteLine($"Status: {(int)rest.StatusCode} - {rest.StatusCode}");
            System.Diagnostics.Debug.WriteLine(response);
            // Access token expired
            if (rest.StatusCode == HttpStatusCode.Unauthorized)
            {
                bool refresh = await RefreshTokenAsync();
                if (refresh)
                {
                    // Retry with new token
                    _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Utility.SessionHelper.GetUser().getToken);
                    rest = await _client.GetAsync(url);
                }
            }
            tdata = await ReadAsString<TData>(rest);
            int count = 0;
            if (tdata.Data is System.Collections.ICollection collection)
            {
                count = collection.Count;
            }
            return tdata;
        }



         

        private static async Task<bool> RefreshTokenAsync()
        {
            try
            {
                // refreshToken was hardcoded to "" here, which the API's /Users/Refresh
                // silently rejects (no Data comes back), so this always returned false and
                // let the original 401 propagate as a hard "session expired" instead of
                // transparently refreshing -- even though the user's login session was
                // otherwise still perfectly valid. AuthController.Refreshtoken() (the
                // explicit "refresh" action, already working) sends a fresh GUID instead;
                // matching that is what makes this auto-refresh path actually succeed.
                var request = new
                {
                    accessToken = SessionHelper.GetUser().getToken,
                    refreshToken = Guid.NewGuid().ToString()
                };
                var Return = await Services.PostAsync<UserModels>("/Users/Refresh", request);
                if (Return != null)
                {
                    if (Return.Data != null)
                    {
                        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Return.Data.accessToken);
                        Utility.SessionHelper.GetUser().getToken = Return.Data.accessToken;
                        return true;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }
        private static async Task<ResponseApiModel<TData>> ReadAsString<TData>(HttpResponseMessage rest)
        {
            Logger logger = LogManager.GetCurrentClassLogger();
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();
            string responseBody = await rest.Content.ReadAsStringAsync();
            try
            {
                if (rest.IsSuccessStatusCode)
                {
                    //logger.Warn("rest LogError: - " + responseBody + ". Data : " + rest);
                    tdata.Data = JsonConvert.DeserializeObject<TData>(responseBody);
                    tdata.StatusCode = rest.StatusCode.ToString();
                    tdata.IsSuccessStatusCode = rest.IsSuccessStatusCode;
                    //if (rest.StatusCode == HttpStatusCode.Unauthorized)
                    //{
                    //    tdata.StatusCode = "401";
                    //    tdata.Message = "Unauthorized";
                    //    return tdata;
                    //}
                }
                else
                {
                    logger.Error("rest LogError: - " + responseBody + ". Data : " + rest);
                    var res = JsonConvert.DeserializeObject<dynamic>(responseBody);
                    tdata.IsSuccessStatusCode = rest.IsSuccessStatusCode;
                    if (res != null)
                    {
                        string message = res.message;
                        if (string.IsNullOrEmpty(message))
                        {
                            // ASP.NET Core's [ApiController] automatic model-validation
                            // failures come back as a ValidationProblemDetails body
                            // ({"title": "...", "errors": {"Field": ["msg", ...]}}),
                            // which has no "message" property -- surface that instead
                            // of silently falling back to a generic "Save failed.".
                            string title = res.title;
                            var errorLines = new List<string>();
                            if (res.errors != null)
                            {
                                foreach (var prop in (JObject)res.errors)
                                {
                                    foreach (var msg in prop.Value)
                                        errorLines.Add(msg.ToString());
                                }
                            }
                            message = errorLines.Count > 0
                                ? string.Join(" ", errorLines)
                                : title;
                        }
                        tdata.Message = message;
                    }
                    tdata.StatusCode = rest.StatusCode.ToString();
                }
            }
            catch (Exception ex)
            {
                // The API can answer with a plain-text/HTML body (e.g. a routing
                // error) instead of JSON, even on a 2xx. Newtonsoft throws in that
                // case -- degrade to a failed response instead of a 500/YSOD so the
                // caller's existing "!IsSuccessStatusCode" handling can show it.
                logger.Error("rest exception LogError: - " + ex.Message + ". Data : " + rest + ". Body : " + responseBody);
                tdata.IsSuccessStatusCode = false;
                tdata.StatusCode = rest.StatusCode.ToString();
                tdata.Message = string.IsNullOrWhiteSpace(responseBody) ? ex.Message : responseBody;
            }

            return tdata;
        }
        public static async Task<ResponseApiModel<TData>> PostDBAsync<TData>(string url, object model, string dbname, Type type = null)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();
            JsonContent content = JsonContent.Create(model);
            var _client = NewClient();
            _client.DefaultRequestHeaders.Add("x-module", "PacketTea");
            _client.DefaultRequestHeaders.Add("x-docyear", Utility.SessionHelper.GetUser().DocYear);
            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))
            {
                _client.DefaultRequestHeaders.Add("Authorization", "Bearer " + Utility.SessionHelper.GetUser().getToken);
            }

            _client.DefaultRequestHeaders.Add("x-database", dbname);

            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }
            if (!String.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }
            var rest = await _client.PostAsync(url, content);
            tdata = await ReadAsString<TData>(rest);
            return tdata;
        }

        public static async Task<ResponseApiModel<TData>> FinanceGetAsync<TData>(string url)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();

            var _client = NewClient();

            _client.DefaultRequestHeaders.Add("x-module", "Finance");

            _client.DefaultRequestHeaders.Add(
                "x-docyear",
                Utility.SessionHelper.GetUser().DocYear
            );

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))
            {
                _client.DefaultRequestHeaders.Add(
                    "Authorization",
                    "Bearer " + Utility.SessionHelper.GetUser().getToken
                );
            }

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getDbName))
            {
                var financedb = Utility.SessionHelper.GetUser().Financedb;
                _client.DefaultRequestHeaders.Add(
                    "x-database", financedb);
            }

            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }
            if (!String.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }

            var rest = await _client.GetAsync(url);

            tdata = await ReadAsString<TData>(rest);

            return tdata;
        }

        public static async Task<ResponseApiModel<TData>> FinancePostAsync<TData>(
    string url,
    object model,
    Type type = null)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();

            JsonContent content = JsonContent.Create(model);

            var _client = NewClient();

            _client.DefaultRequestHeaders.Add("x-module", "Finance");

            _client.DefaultRequestHeaders.Add(
                "x-docyear",
                Utility.SessionHelper.GetUser().DocYear
            );

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))
            {
                _client.DefaultRequestHeaders.Add(
                    "Authorization",
                    "Bearer " + Utility.SessionHelper.GetUser().getToken
                );
            }

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getDbName))
            {
                var financedb = Utility.SessionHelper.GetUser().Financedb;

                _client.DefaultRequestHeaders.Add(
                    "x-database",
                    financedb
                );
            }

            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }

            if (!string.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }

            var rest = await _client.PostAsync(url, content);

            tdata = await ReadAsString<TData>(rest);

            return tdata;
        }

        // TB Sales modules (Production Entry / Market Return / Other Invoice) store their
        // data in the Sales schema (CLASSIC_CONTROL.SCHEMA_SALES, e.g. "FIN_JSTIL2027"),
        // not the unit's normal operating schema -- same cross-schema idea as
        // FinanceGetAsync/FinancePostAsync above, just routed through Salesdb instead of
        // Financedb. x-module stays "PacketTea" (not a new module string) so the API's
        // existing PACKETTEA JwtMiddleware branch and NHibernate mapping namespaces keep
        // working unchanged -- only the schema/connection changes.
        public static async Task<ResponseApiModel<TData>> SalesGetAsync<TData>(string url)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();

            var _client = NewClient();

            _client.DefaultRequestHeaders.Add("x-module", "PacketTea");

            _client.DefaultRequestHeaders.Add(
                "x-docyear",
                Utility.SessionHelper.GetUser().DocYear
            );

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))
            {
                _client.DefaultRequestHeaders.Add(
                    "Authorization",
                    "Bearer " + Utility.SessionHelper.GetUser().getToken
                );
            }

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getDbName))
            {
                var salesdb = Utility.SessionHelper.GetUser().Salesdb;
                _client.DefaultRequestHeaders.Add(
                    "x-database", salesdb);
            }

            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }
            if (!String.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }

            var rest = await _client.GetAsync(url);

            tdata = await ReadAsString<TData>(rest);

            return tdata;
        }

        public static async Task<ResponseApiModel<TData>> SalesPostAsync<TData>(
            string url,
            object model,
            Type type = null)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();

            JsonContent content = JsonContent.Create(model);

            var _client = NewClient();

            _client.DefaultRequestHeaders.Add("x-module", "PacketTea");

            _client.DefaultRequestHeaders.Add(
                "x-docyear",
                Utility.SessionHelper.GetUser().DocYear
            );

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))
            {
                _client.DefaultRequestHeaders.Add(
                    "Authorization",
                    "Bearer " + Utility.SessionHelper.GetUser().getToken
                );
            }

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getDbName))
            {
                var salesdb = Utility.SessionHelper.GetUser().Salesdb;

                _client.DefaultRequestHeaders.Add(
                    "x-database",
                    salesdb
                );
            }

            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }

            if (!string.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }

            var rest = await _client.PostAsync(url, content);

            tdata = await ReadAsString<TData>(rest);

            return tdata;
        }

        public static async Task<ResponseApiModel<TData>> BoughtleafGetAsync<TData>(string url)
        {
            ResponseApiModel<TData> tdata = new ResponseApiModel<TData>();

            var _client = NewClient();

            _client.DefaultRequestHeaders.Add("x-module", "Boughtleaf");

            _client.DefaultRequestHeaders.Add(
                "x-docyear",
                Utility.SessionHelper.GetUser().DocYear
            );

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getToken))
            {
                _client.DefaultRequestHeaders.Add(
                    "Authorization",
                    "Bearer " + Utility.SessionHelper.GetUser().getToken
                );
            }

            if (!string.IsNullOrEmpty(Utility.SessionHelper.GetUser().getDbName))
            {
                var factoryedb = Utility.SessionHelper.GetUser().Factorydb;
                _client.DefaultRequestHeaders.Add(
                    "x-database", factoryedb);
            }

            if (!string.IsNullOrEmpty(_dbType))
            {
                _client.DefaultRequestHeaders.Add("x-dbtype", _dbType);
            }
            if (!String.IsNullOrEmpty(_baseDomain))
            {
                url = _baseDomain + url;
            }

            var rest = await _client.GetAsync(url);

            tdata = await ReadAsString<TData>(rest);

            return tdata;
        }


    }

    public class UnauthorizedModel
    {
        public string message { get; set; }
    }
}