using System.Collections.Generic;
using System.Threading.Tasks;

// Engine-free HTTP seam. The game uses UnityHttpTransport; tests use a fake.
namespace Otuken.Online
{
    public sealed class HttpRequest
    {
        public string Method = "GET";
        public string Url = "";
        public string Body;                    // UTF-8 JSON or null
        public int TimeoutSeconds = 15;
        public readonly Dictionary<string, string> Headers = new Dictionary<string, string>();

        public string Header(string name) => Headers.TryGetValue(name, out var v) ? v : null;
    }

    public sealed class HttpResponse
    {
        /// <summary>HTTP status, or 0 when the request never got an answer (offline, DNS, TLS, timeout).</summary>
        public readonly int Status;
        public readonly string Body;

        public HttpResponse(int status, string body)
        {
            Status = status;
            Body = body ?? "";
        }

        public bool Ok => Status >= 200 && Status < 300;
        public bool NoAnswer => Status == 0;
        public bool ServerError => Status >= 500;
        /// <summary>The server answered and refused: retrying the same request will not help.</summary>
        public bool ClientError => Status >= 400 && Status < 500;

        public static HttpResponse Offline() => new HttpResponse(0, "");
    }

    public interface IHttpTransport
    {
        /// <summary>Never throws for network problems: those come back as status 0.</summary>
        Task<HttpResponse> SendAsync(HttpRequest request);
    }
}
