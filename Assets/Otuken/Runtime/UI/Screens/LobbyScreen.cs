using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// PLAYER MATCH panel (SPEC 8.2.27) over <see cref="ILobbyService"/>. Browser: rooms on this network (up to 3
    /// rows with JOIN), room password + HOST, JOIN BY ADDRESS, CLOSE. Room view: two team columns of 5 seats (empty
    /// seats show "Bot"), SWITCH SIDE, READY, START / WAITING… and LEAVE. Without a lobby service it says so.
    /// </summary>
    public sealed class LobbyScreen : UiScreen
    {
        const float W = 760f, H = 560f;
        Image _panel;
        Text _title, _status;
        RectTransform _content;
        ILobbyService _lobby;
        string _password = "", _address = "";
        int _seenRooms = -1;
        float _poll;

        public LobbyScreen(UiRoot ui) : base(ui, "Lobby") { }

        public override void Build()
        {
            UiKit.Stretch(UiKit.Panel(Root, "Dim", UiPalette.Modal).rectTransform);
            _panel = UiKit.Panel(Root, "Panel", UiPalette.Felt);
            _panel.gameObject.AddComponent<Outline>().effectColor = UiPalette.Line;
            UiKit.PlaceAt(_panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
            _title = UiKit.Label(_panel.transform, "", 26, UiPalette.Bone, TextAnchor.MiddleCenter, true);
            UiKit.Place(_title.rectTransform, 0f, 12f, W, 36f);
            _content = UiKit.Node("Content", _panel.transform);
            UiKit.Place(_content, 0f, 56f, W, H - 110f);
            _status = UiKit.Label(_panel.transform, "", 12, UiPalette.Ash, TextAnchor.MiddleCenter);
            UiKit.Place(_status.rectTransform, 16f, H - 50f, W - 32f, 18f);
        }

        public override void Show()
        {
            if (_lobby == null && Services.TryGet(out _lobby))
            {
                _lobby.Changed += OnLobbyChanged;
                _lobby.Refused += key => { _status.text = T(key); _status.color = UiPalette.Red; };
            }
            base.Show();
        }

        void OnLobbyChanged()
        {
            if (Visible) Refresh();
        }

        public override void Refresh()
        {
            float scale = Mathf.Min(1f, (Safe.height - 16f) / H, (Safe.width - 16f) / W);
            _panel.rectTransform.localScale = new Vector3(scale, scale, 1f);
            _title.text = Up("vs_players");
            for (int i = _content.childCount - 1; i >= 0; i--) Object.Destroy(_content.GetChild(i).gameObject);
            if (_lobby == null)
            {
                var none = UiKit.Label(_content, T("net_failed"), 16, UiPalette.Ash, TextAnchor.MiddleCenter);
                UiKit.Place(none.rectTransform, 0f, 100f, W, 40f);
                CloseButton(W * 0.5f - 100f, 340f, 200f);
                return;
            }
            if (_lobby.InRoom) BuildRoom();
            else BuildBrowser();
        }

        void CloseButton(float x, float y, float w)
        {
            var b = UiKit.Button(_content, Up("close"), Ui.ClosePanel, size: 16);
            UiKit.Place((RectTransform)b.transform, x, y, w, 40f);
        }

        void BuildBrowser()
        {
            var s = Ui.Settings;
            var head = UiKit.Label(_content, Up("net_rooms"), 13, UiPalette.Ash, TextAnchor.MiddleLeft, true);
            UiKit.Place(head.rectTransform, 24f, 0f, W - 48f, 18f);
            var rooms = _lobby.DiscoveredRooms;
            _seenRooms = rooms.Count;
            float y = 24f;
            bool phone = Ui.IsPhone;
            int shown = 0;
            for (int i = 0; i < rooms.Count && shown < 3; i++)
            {
                var r = rooms[i];
                if (r.Mobile != phone) continue;   // phones only meet phones, PCs only PCs
                shown++;
                var row = UiKit.Panel(_content, "Room", UiPalette.Felt2, false);
                UiKit.Place(row.rectTransform, 24f, y, W - 48f, 52f);
                var name = UiKit.Label(row.transform, (r.Locked ? "[" + T("net_locked") + "] " : "") + r.Name + "   " + T(LocKeys.Map(r.MapKey)) + "   " + r.Players + "/10", 16, UiPalette.Bone);
                UiKit.Place(name.rectTransform, 14f, 0f, W - 220f, 52f);
                string address = r.Address;
                var join = UiKit.Button(row.transform, Up("net_join"), () => _lobby.Join(address, _password), primary: true, size: 16);
                UiKit.Place((RectTransform)join.transform, W - 48f - 140f, 8f, 128f, 36f);
                y += 58f;
            }
            if (shown == 0)
            {
                var searching = UiKit.Label(_content, T("net_searching"), 14, UiPalette.Ash, TextAnchor.MiddleCenter);
                UiKit.Place(searching.rectTransform, 24f, y, W - 48f, 52f);
                y += 58f;
            }
            y = Mathf.Max(y, 210f);

            var passLabel = UiKit.Label(_content, Up("net_pass"), 13, UiPalette.Ash, TextAnchor.MiddleLeft, true);
            UiKit.Place(passLabel.rectTransform, 24f, y, 300f, 18f);
            var pass = UiKit.Field(_content, _password, 24, v => _password = v, T("net_pass_hint"));
            pass.contentType = InputField.ContentType.Password;
            UiKit.Place((RectTransform)pass.transform, 24f, y + 22f, 340f, 42f);
            var host = UiKit.Button(_content, Up(string.IsNullOrEmpty(_password) ? "net_host" : "net_host_locked"),
                                    () => _lobby.Host(s.Hero, _password, s.Map), primary: true, size: 16);
            UiKit.Place((RectTransform)host.transform, 380f, y + 22f, W - 404f, 42f);
            y += 80f;

            var addrLabel = UiKit.Label(_content, Up("net_by_address"), 13, UiPalette.Ash, TextAnchor.MiddleLeft, true);
            UiKit.Place(addrLabel.rectTransform, 24f, y, 300f, 18f);
            var addr = UiKit.Field(_content, _address, 64, v => _address = v, "192.168.1.20");
            addr.contentType = InputField.ContentType.Standard;
            UiKit.Place((RectTransform)addr.transform, 24f, y + 22f, 340f, 42f);
            var joinAddr = UiKit.Button(_content, Up("net_join"), () => { if (!string.IsNullOrEmpty(_address)) _lobby.Join(_address.Trim(), _password); }, size: 16);
            UiKit.Place((RectTransform)joinAddr.transform, 380f, y + 22f, W - 404f, 42f);
            CloseButton(W * 0.5f - 100f, H - 110f - 44f, 200f);
        }

        void BuildRoom()
        {
            var s = Ui.Settings;
            var seats = _lobby.Seats;
            var mine = default(SeatInfo);
            bool haveMine = false;
            int me = _lobby.LocalSeat;              // names are not unique: the service knows which entry is ours
            if (me >= 0 && me < seats.Count) { mine = seats[me]; haveMine = true; }
            var name = UiKit.Label(_content, _lobby.RoomName, 16, UiPalette.Gold, TextAnchor.MiddleCenter, true);
            UiKit.Place(name.rectTransform, 0f, 0f, W, 20f);
            float colW = (W - 72f) / 2f;
            for (int team = 0; team < 2; team++)
            {
                float x = 24f + team * (colW + 24f);
                var head = UiKit.Label(_content, Up(team == 0 ? "team_tengri" : "team_erlik"), 13, team == 0 ? UiPalette.Team0 : UiPalette.Team1, TextAnchor.MiddleLeft, true);
                UiKit.Place(head.rectTransform, x, 28f, colW, 18f);
                var inTeam = new List<SeatInfo>();
                foreach (var seat in seats) if (seat.Team == team) inTeam.Add(seat);
                for (int i = 0; i < MatchRules.TeamSize; i++)
                {
                    var row = UiKit.Panel(_content, "Seat", UiPalette.Felt2, false);
                    UiKit.Place(row.rectTransform, x, 52f + i * 44f, colW, 38f);
                    string text;
                    Color col = UiPalette.Ash;
                    if (i < inTeam.Count && inTeam[i].IsHuman)
                    {
                        var h = HeroRoster.Load().Find(inTeam[i].HeroKey);
                        text = inTeam[i].Name + "  ·  " + (h != null ? h.Stats.DisplayName : inTeam[i].HeroKey);
                        col = UiPalette.Bone;
                        var token = UiKit.Circle(row.transform, "Token", h != null ? h.Color : Color.white);
                        UiKit.Place(token.rectTransform, 8f, 8f, 22f, 22f);
                    }
                    else text = T("net_bot_seat");
                    var lbl = UiKit.Label(row.transform, text, 14, col);
                    UiKit.Place(lbl.rectTransform, 38f, 0f, colW - 46f, 38f);
                }
            }
            float by = 52f + MatchRules.TeamSize * 44f + 12f;
            float bw = (W - 48f - 3 * 8f) / 4f;
            int myTeam = haveMine ? mine.Team : 0;
            var sw = UiKit.Button(_content, Up("net_team"), () => _lobby.SetMe(s.Hero, 1 - myTeam, false), size: 15);
            UiKit.Place((RectTransform)sw.transform, 24f, by, bw, 42f);
            var ready = UiKit.Button(_content, Up("net_ready"), () => _lobby.SetMe(s.Hero, myTeam, true), size: 15);
            UiKit.Place((RectTransform)ready.transform, 24f + (bw + 8f), by, bw, 42f);
            var start = UiKit.Button(_content, Up(_lobby.IsHost ? "net_start" : "net_wait"), () => { if (_lobby.IsHost) _lobby.StartMatch(s.Difficulty); },
                                     primary: _lobby.IsHost, size: 15);
            start.interactable = _lobby.IsHost;
            UiKit.Place((RectTransform)start.transform, 24f + 2 * (bw + 8f), by, bw, 42f);
            var leave = UiKit.Button(_content, Up("net_leave"), () => _lobby.Leave(), size: 15);
            UiKit.Place((RectTransform)leave.transform, 24f + 3 * (bw + 8f), by, bw, 42f);
        }

        public override void Tick(float dt)
        {
            // Rooms arrive on the LAN beacon; refresh the browser when the list changes.
            _poll += dt;
            if (_poll < 0.5f || _lobby == null || _lobby.InRoom) return;
            _poll = 0f;
            if (_lobby.DiscoveredRooms.Count != _seenRooms) Refresh();
        }
    }
}
