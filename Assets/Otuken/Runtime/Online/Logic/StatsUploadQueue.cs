using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Otuken.Online
{
    /// <summary>
    /// Match results waiting to be sent. Survives restarts (saved next to the stats), sends in batches, and keeps
    /// only the newest <see cref="Capacity"/> rows so a device that never goes online can't grow it forever.
    /// </summary>
    public sealed class StatsUploadQueue
    {
        public const int Capacity = 100;
        public const int BatchSize = 20;

        readonly List<JObject> _rows = new List<JObject>();

        public int Count => _rows.Count;

        public void Enqueue(JObject row)
        {
            if (row == null) return;
            _rows.Add(row);
            if (_rows.Count > Capacity) _rows.RemoveRange(0, _rows.Count - Capacity);
        }

        /// <summary>The oldest rows, at most <see cref="BatchSize"/>, as a JSON array (copies).</summary>
        public JArray PeekBatch()
        {
            var a = new JArray();
            for (int i = 0; i < _rows.Count && i < BatchSize; i++) a.Add(_rows[i].DeepClone());
            return a;
        }

        public void RemoveFirst(int n)
        {
            n = Math.Max(0, Math.Min(n, _rows.Count));
            _rows.RemoveRange(0, n);
        }

        public int RemoveWhere(Predicate<JObject> match) => _rows.RemoveAll(match);

        public string ToJson() => new JArray(_rows).ToString(Formatting.None);

        public static StatsUploadQueue FromJson(string json)
        {
            var q = new StatsUploadQueue();
            if (string.IsNullOrWhiteSpace(json)) return q;
            try
            {
                foreach (var t in JArray.Parse(json))
                    if (t is JObject o) q.Enqueue(o);
            }
            catch (Exception) { return new StatsUploadQueue(); }
            return q;
        }
    }

    public enum UploadResult
    {
        Sent,       // remove the batch
        Retry,      // keep it, try again later (offline, 5xx, not signed in yet)
        Rejected,   // the server refused the data itself: drop the batch so it can't block the queue
    }

    /// <summary>The account side of uploads. Implemented by AccountService.</summary>
    public interface IMatchUploader
    {
        /// <summary>The build has uploads switched on and someone is signed in (results are queued then).</summary>
        bool UploadsEnabled { get; }
        bool SignedIn { get; }
        string AccountId { get; }
        /// <summary>Uploads can go out right now (live access token).</summary>
        bool CanUpload { get; }
        System.Threading.Tasks.Task<UploadResult> UploadMatchesAsync(JArray rows);
    }
}
