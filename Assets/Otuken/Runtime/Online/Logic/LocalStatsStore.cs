using System;
using System.Threading.Tasks;
using Otuken.Core;

namespace Otuken.Online
{
    /// <summary>
    /// IStatsStore: career stats on the device (SPEC 7.7.1, 13.4). When the build enables uploads and a player is
    /// signed in, each result is also queued and sent to the backend; offline results wait in the queue.
    /// The caller decides what counts (no demo, tutorial or practice matches).
    /// </summary>
    public sealed class LocalStatsStore : IStatsStore
    {
        public const string StatsFile = "stats.json";
        public const string QueueFile = "stats-queue.json";
        const string OwnerKey = "owner";

        readonly ITextStore _files;
        readonly IMatchUploader _uploader;
        readonly Action<string> _log;
        Task _flushing;

        public CareerStats Career { get; }
        public StatsUploadQueue Queue { get; }

        public LocalStatsStore(ITextStore files, IMatchUploader uploader = null, Action<string> log = null)
        {
            _files = files ?? new MemoryTextStore();
            _uploader = uploader;
            _log = log ?? (_ => { });
            Career = CareerStats.FromJson(_files.Read(StatsFile));
            Queue = StatsUploadQueue.FromJson(_files.Read(QueueFile));
        }

        public int Matches => Career.Matches;
        public int Wins => Career.Wins;
        public string ExportJson() => Career.ToJson(true);

        public void Record(MatchSummary summary)
        {
            Career.Record(summary);
            Save(StatsFile, Career.ToJson());
            if (_uploader != null && _uploader.UploadsEnabled && _uploader.SignedIn)
            {
                var row = SupabaseApi.MatchRow(summary);
                row[OwnerKey] = _uploader.AccountId;   // local only, stripped before sending
                Queue.Enqueue(row);
                Save(QueueFile, Queue.ToJson());
                _ = FlushAsync();
            }
        }

        /// <summary>Sends queued results while possible. Safe to call often (App: on account change and every minute).</summary>
        public Task FlushAsync()
        {
            if (_flushing != null && !_flushing.IsCompleted) return _flushing;
            _flushing = DoFlushAsync();
            return _flushing;
        }

        async Task DoFlushAsync()
        {
            try
            {
                if (_uploader == null || Queue.Count == 0 || !_uploader.CanUpload) return;
                DropOtherAccounts(_uploader.AccountId);
                for (int round = 0; round < 10 && Queue.Count > 0 && _uploader.CanUpload; round++)
                {
                    var batch = Queue.PeekBatch();
                    foreach (var t in batch) ((Newtonsoft.Json.Linq.JObject)t).Remove(OwnerKey);
                    var result = await _uploader.UploadMatchesAsync(batch);
                    if (result == UploadResult.Retry) break;
                    if (result == UploadResult.Rejected) _log("dropped " + batch.Count + " match results the server refused");
                    Queue.RemoveFirst(batch.Count);
                    Save(QueueFile, Queue.ToJson());
                }
            }
            catch (Exception e) { _log("stats flush failed: " + e.GetType().Name); }
        }

        /// <summary>Results queued under another account must never be sent as the current one.</summary>
        void DropOtherAccounts(string accountId)
        {
            int dropped = Queue.RemoveWhere(row => (string)row[OwnerKey] != accountId);
            if (dropped == 0) return;
            _log("dropped " + dropped + " match results queued under another account");
            Save(QueueFile, Queue.ToJson());
        }

        void Save(string name, string json)
        {
            try { _files.Write(name, json); }
            catch (Exception e) { _log("could not save " + name + ": " + e.GetType().Name); }
        }
    }
}
