using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.Online.Tests
{
    public class StatsTests
    {
        static MatchSummary Match(string hero, GameMode mode, int team, int winner, int kills = 5, int deaths = 2) => new MatchSummary
        {
            MapKey = "otuken", Mode = mode, HeroKey = hero, Team = team, Winner = winner,
            Kills = kills, Deaths = deaths, Assists = 3, BestStreak = kills, Dealt = 1234.56f, Healed = 10f, Seconds = 300f,
        };

        [Test]
        public void Career_CountsWinsLossesDraws_PerHeroAndMode()   // SPEC 7.7.1
        {
            var c = new CareerStats();
            c.Record(Match("alp", GameMode.Control, 0, 0, kills: 7));
            c.Record(Match("alp", GameMode.Ctf, 0, 1));
            c.Record(Match("umay", GameMode.Control, 1, -1));
            Assert.AreEqual(3, c.Matches);
            Assert.AreEqual(1, c.Wins);
            Assert.AreEqual(1, c.Losses);
            Assert.AreEqual(1, c.Draws);
            Assert.AreEqual(17, c.Kills);
            Assert.AreEqual(7, c.BestStreak);
            Assert.AreEqual(900, c.Seconds, 1e-3);
            Assert.AreEqual(2, c.Heroes["alp"].Matches);
            Assert.AreEqual(1, c.Heroes["alp"].Wins);
            Assert.AreEqual(2, c.Modes["control"].Matches);
            Assert.AreEqual(1, c.Modes["control"].Wins);
            Assert.AreEqual(0, c.Modes["ctf"].Wins);
        }

        [Test]
        public void Career_RoundTripsThroughJson_AndSurvivesBrokenFiles()
        {
            var c = new CareerStats();
            c.Record(Match("bozkurt", GameMode.Escort, 0, 0));
            var back = CareerStats.FromJson(c.ToJson());
            Assert.AreEqual(c.ToJson(), back.ToJson());
            Assert.AreEqual(1, back.Heroes["bozkurt"].Wins);
            Assert.AreEqual(1234.6, back.Dealt, 1e-6);
            Assert.AreEqual(0, CareerStats.FromJson("{oops").Matches);
            Assert.AreEqual(0, CareerStats.FromJson(null).Matches);
        }

        [Test]
        public void Store_SavesAndReloads_WithoutUploadsWhenOffline()
        {
            var files = new MemoryTextStore();
            var store = new LocalStatsStore(files);
            store.Record(Match("alp", GameMode.Control, 0, 0));
            Assert.AreEqual(1, store.Matches);
            Assert.AreEqual(1, store.Wins);
            var again = new LocalStatsStore(files);
            Assert.AreEqual(1, again.Matches);
            Assert.AreEqual(1, (int)JObject.Parse(again.ExportJson())["career"]["wins"]);
            Assert.IsFalse(files.Files.ContainsKey(LocalStatsStore.QueueFile));
        }

        [Test]
        public void Queue_KeepsTheNewestRows_AndBatches()
        {
            var q = new StatsUploadQueue();
            for (int i = 0; i < StatsUploadQueue.Capacity + 5; i++) q.Enqueue(new JObject { ["n"] = i });
            Assert.AreEqual(StatsUploadQueue.Capacity, q.Count);
            var batch = q.PeekBatch();
            Assert.AreEqual(StatsUploadQueue.BatchSize, batch.Count);
            Assert.AreEqual(5, (int)batch[0]["n"]);
            q.RemoveFirst(batch.Count);
            Assert.AreEqual(StatsUploadQueue.Capacity - StatsUploadQueue.BatchSize, q.Count);
            Assert.AreEqual(q.Count, StatsUploadQueue.FromJson(q.ToJson()).Count);
            Assert.AreEqual(0, StatsUploadQueue.FromJson("[broken").Count);
        }

        // ---- uploads through the real AccountService and a fake backend ----

        FakeBackend _backend;
        AccountService _account;
        MemoryTextStore _files;
        LocalStatsStore _stats;

        void Build(bool uploads)
        {
            _backend = new FakeBackend { Username = "Bozkurt" };
            _account = new AccountService(Kit.Config(uploads), _backend.Http, new MemorySecretStore(), () => 1000);
            _files = new MemoryTextStore();
            _stats = new LocalStatsStore(_files, _account);
            Assert.IsTrue(_account.SignInWithEmailAsync("player-one", "right-password").GetAwaiter().GetResult());
        }

        [Test]
        public void UploadsOff_NothingIsQueuedOrSent()
        {
            Build(uploads: false);
            _stats.Record(Match("alp", GameMode.Control, 0, 0));
            Assert.AreEqual(0, _stats.Queue.Count);
            Assert.AreEqual(0, _backend.Http.Count("match_results"));
        }

        [Test]
        public void Offline_ResultsWait_ThenGoOutInOneBatch()
        {
            Build(uploads: true);
            _backend.Online = false;
            _stats.Record(Match("alp", GameMode.Control, 0, 0));
            _stats.Record(Match("alp", GameMode.Ctf, 0, 1));
            Assert.AreEqual(2, _stats.Queue.Count);
            Assert.AreEqual(2, StatsUploadQueue.FromJson(_files.Files[LocalStatsStore.QueueFile]).Count);

            _backend.Online = true;
            _stats.FlushAsync().GetAwaiter().GetResult();
            Assert.AreEqual(0, _stats.Queue.Count);
            var upload = _backend.Http.Sent.FindLast(r => r.Url.Contains("match_results"));
            Assert.AreEqual(Kit.Url + "/rest/v1/match_results", upload.Url);
            Assert.AreEqual("return=minimal", upload.Header("Prefer"));
            var rows = JArray.Parse(upload.Body);
            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("win", (string)rows[0]["result"]);
            Assert.AreEqual("loss", (string)rows[1]["result"]);
            Assert.AreEqual("ctf", (string)rows[1]["mode"]);
            Assert.IsNull(rows[0]["owner"]);   // local bookkeeping never leaves the device
            Assert.IsNull(rows[0]["user_id"]); // the server fills it from the token
        }

        [Test]
        public void RefusedRows_AreDropped_SoTheQueueNeverJams()
        {
            Build(uploads: true);
            _backend.UploadStatus = 400;
            _stats.Record(Match("alp", GameMode.Control, 0, 0));
            Assert.AreEqual(0, _stats.Queue.Count);
            Assert.AreEqual(1, _stats.Matches);
        }

        [Test]
        public void ServerTrouble_KeepsRowsForLater()
        {
            Build(uploads: true);
            _backend.UploadStatus = 503;
            _stats.Record(Match("alp", GameMode.Control, 0, 0));
            Assert.AreEqual(1, _stats.Queue.Count);
        }

        [Test]
        public void RowsFromAnotherAccount_AreNeverSentAsTheCurrentOne()
        {
            Build(uploads: true);
            _backend.Online = false;
            _stats.Record(Match("alp", GameMode.Control, 0, 0));
            _stats.Queue.Enqueue(new JObject { ["owner"] = "someone-else", ["kills"] = 1 });
            _backend.Online = true;
            _stats.FlushAsync().GetAwaiter().GetResult();
            var rows = JArray.Parse(_backend.Http.Sent.FindLast(r => r.Url.Contains("match_results")).Body);
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(0, _stats.Queue.Count);
        }

        [Test]
        public void SignedOut_ResultsStayOnTheDeviceOnly()
        {
            Build(uploads: true);
            _account.SignOutAsync().GetAwaiter().GetResult();
            _stats.Record(Match("alp", GameMode.Control, 0, 0));
            Assert.AreEqual(0, _stats.Queue.Count);
            Assert.AreEqual(1, _stats.Matches);
        }
    }
}
