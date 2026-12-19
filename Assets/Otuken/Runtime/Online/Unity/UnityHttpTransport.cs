using System.Text;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace Otuken.Online
{
    /// <summary>
    /// IHttpTransport over UnityWebRequest (SPEC 13.1.6). Call from the main thread; awaiting continues there
    /// through Unity's synchronisation context. TLS certificates are validated by the platform (no handler
    /// override). Never logs requests: headers and bodies carry keys and tokens.
    /// </summary>
    public sealed class UnityHttpTransport : IHttpTransport
    {
        public Task<HttpResponse> SendAsync(HttpRequest request)
        {
            var tcs = new TaskCompletionSource<HttpResponse>();
            UnityWebRequest req;
            try
            {
                req = new UnityWebRequest(request.Url, request.Method) { downloadHandler = new DownloadHandlerBuffer() };
                if (request.Body != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(request.Body)) { contentType = "application/json" };
                }
                foreach (var h in request.Headers) req.SetRequestHeader(h.Key, h.Value);
                req.timeout = request.TimeoutSeconds;
            }
            catch (System.Exception)
            {
                tcs.SetResult(HttpResponse.Offline());
                return tcs.Task;
            }

            var op = req.SendWebRequest();
            op.completed += _ =>
            {
                var noAnswer = req.result == UnityWebRequest.Result.ConnectionError
                               || req.result == UnityWebRequest.Result.DataProcessingError;
                var response = noAnswer ? HttpResponse.Offline() : new HttpResponse((int)req.responseCode, req.downloadHandler?.text);
                req.Dispose();
                tcs.TrySetResult(response);
            };
            return tcs.Task;
        }
    }
}
