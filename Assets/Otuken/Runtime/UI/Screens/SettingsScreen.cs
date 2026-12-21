using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Settings modal (SPEC 9.1.1): 660×640, six tabs, choice rows and steppers from <see cref="SettingsRows"/>, a
    /// note line and CLOSE. Every edit goes through <see cref="ISettingsService.Change"/>, which clamps, saves and
    /// raises Changed; the rows re-read the result. PC key rebinding is a sub-panel using the Input System's
    /// interactive rebinding; overrides are saved as JSON in GameSettings.KeyBindingsJson.
    /// </summary>
    public sealed class SettingsScreen : UiScreen
    {
        const float W = 660f, H = 640f;
        Image _panel;
        Text _title, _note;
        readonly Button[] _tabs = new Button[6];
        RectTransform _content;
        Button _close;
        SettingsTab _tab = SettingsTab.Game;
        bool _keys;
        InputActionRebindingExtensions.RebindingOperation _rebind;
        readonly List<SettingsRow> _rows = new List<SettingsRow>();
        readonly AccountRow _account = new AccountRow();

        public SettingsScreen(UiRoot ui) : base(ui, "Settings") { }

        /// <summary>Open on a tab (first launch opens Game, 8.2.2; the voice note opens Voice chat, 19.4.12).</summary>
        public void OpenTab(SettingsTab tab)
        {
            _tab = tab;
            _keys = false;
            Ui.Show(ScreenId.Settings);
            Refresh();
        }

        public override void Build()
        {
            UiKit.Stretch(UiKit.Panel(Root, "Dim", UiPalette.Modal).rectTransform);
            _panel = UiKit.Panel(Root, "Panel", UiPalette.Felt);
            _panel.gameObject.AddComponent<Outline>().effectColor = UiPalette.Line;
            var p = _panel.transform;
            _title = UiKit.Label(p, "", 30, UiPalette.Bone, TextAnchor.MiddleCenter, true);
            UiKit.Place(_title.rectTransform, 0f, 12f, W, 40f);
            // Round Ötüken mark in the title row.
            UiKit.Place(UiKit.Logo(p, Otuken.Core.AppIcons.LogoRound, "Mark").rectTransform, 16f, 10f, 44f, 44f);
            float tw = (W - 32f - 5 * 4f) / 6f;
            for (int i = 0; i < 6; i++)
            {
                var t = (SettingsTab)i;
                _tabs[i] = UiKit.Button(p, "", () => { _tab = t; _keys = false; _account.Disarm(); CancelRebind(); Refresh(); }, size: 13);
                UiKit.Place((RectTransform)_tabs[i].transform, 16f + i * (tw + 4f), 62f, tw, 40f);
            }
            _content = UiKit.Node("Rows", p);
            UiKit.Place(_content, 0f, 122f, W, H - 122f - 70f);
            _note = UiKit.Label(p, "", 12, UiPalette.Ash, TextAnchor.MiddleCenter);
            UiKit.Place(_note.rectTransform, 16f, H - 66f, W - 32f, 18f);
            _close = UiKit.Button(p, "", Close, primary: true, size: 18);
            UiKit.Place((RectTransform)_close.transform, (W - 200f) * 0.5f, H - 46f, 200f, 36f);
        }

        void Close()
        {
            CancelRebind();
            _keys = false;
            Ui.ClosePanel();
        }

        public override void Hide()
        {
            CancelRebind();
            _account.Disarm();
            base.Hide();
        }

        public override void Refresh()
        {
            // Fit the modal on short phone canvases.
            float scale = Mathf.Min(1f, (Safe.height - 16f) / H, (Safe.width - 16f) / W);
            UiKit.PlaceAt(_panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
            _panel.rectTransform.localScale = new Vector3(scale, scale, 1f);
            _title.text = Up(_keys ? "keys_title" : "settings");
            for (int i = 0; i < 6; i++)
            {
                UiKit.ButtonText(_tabs[i]).text = UiText.Upper(T(SettingsRows.TabKeys[i]));
                UiKit.Select(_tabs[i], (int)_tab == i && !_keys);
            }
            UiKit.ButtonText(_close).text = Up(_keys ? "back" : "close");
            _note.text = "";
            Clear(_content);
            if (_keys) BuildKeys();
            else BuildRows();
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }

        void BuildRows()
        {
            var s = Ui.Settings;
            SettingsRows.For(_tab, Ui.IsPhone, _rows);
            float pitch = Mathf.Min(54f, (H - 210f) / 7f);
            if (_rows.Count > 8) pitch = Mathf.Min(pitch, (H - 192f) / _rows.Count);
            float y = 0f;
            foreach (var row in _rows)
            {
                var r = row;
                if (r.Kind == RowKind.Note)
                {
                    var n = UiKit.Label(_content, T(r.LabelKey), 13, UiPalette.Ash, TextAnchor.MiddleLeft);
                    UiKit.Place(n.rectTransform, 24f, y, W - 48f, pitch * 1.5f);
                    y += pitch * 1.5f;
                    continue;
                }
                var label = UiKit.Label(_content, T(r.LabelKey), 15, UiPalette.Bone);
                UiKit.Place(label.rectTransform, 24f, y, W * 0.4f - 24f, pitch - 6f);
                float cx = W * 0.42f, cw = W - cx - 24f, ch = pitch - 10f;
                switch (r.Kind)
                {
                    case RowKind.Choice:
                    {
                        int cur = r.Get(s);
                        float bw = (cw - (r.Options.Length - 1) * 4f) / r.Options.Length;
                        for (int i = 0; i < r.Options.Length; i++)
                        {
                            int opt = i;
                            string text = r.LiteralOptions ? r.Options[i] : T(r.Options[i]);
                            var b = UiKit.Button(_content, text, () => Ui.ChangeSettings(g => r.Pick(g, opt)), size: 13);
                            UiKit.Place((RectTransform)b.transform, cx + i * (bw + 4f), y, bw, ch);
                            UiKit.Select(b, i == cur);
                            b.interactable = i != r.ReadOnlyOption;
                        }
                        break;
                    }
                    case RowKind.Stepper:
                    {
                        var minus = UiKit.Button(_content, "−", () => Ui.ChangeSettings(g => r.Step(g, -1)), size: 20);
                        UiKit.Place((RectTransform)minus.transform, cx, y, 56f, ch);
                        var v = UiKit.Label(_content, r.Value(s), 16, UiPalette.Gold, TextAnchor.MiddleCenter, true);
                        UiKit.Place(v.rectTransform, cx + 60f, y, cw - 120f, ch);
                        var plus = UiKit.Button(_content, "+", () => Ui.ChangeSettings(g => r.Step(g, 1)), size: 20);
                        UiKit.Place((RectTransform)plus.transform, cx + cw - 56f, y, 56f, ch);
                        break;
                    }
                    case RowKind.Button:
                    {
                        var b = UiKit.Button(_content, UiText.Upper(T(r.LabelKey)), () => DoAction(r.Action), size: 14);
                        UiKit.Place((RectTransform)b.transform, cx, y, cw, ch);
                        break;
                    }
                    case RowKind.Name:
                    {
                        var f = UiKit.Field(_content, s.PlayerName, 16, v => Ui.ChangeSettings(g => g.PlayerName = v));
                        UiKit.Place((RectTransform)f.transform, cx, y, cw, ch);
                        break;
                    }
                }
                y += pitch;
            }
            if (_tab == SettingsTab.Account)
                _note.text = _account.Note(Services.TryGet<IAccountService>(out var acc) ? acc : null, T);
        }

        void DoAction(string action)
        {
            switch (action)
            {
                case "keys:edit": _keys = true; Refresh(); break;
                case "tutorial:again":
                    Ui.ChangeSettings(s => s.TutorialDone = false);
                    Close();
                    break;
                case "logs:open": Application.OpenURL("file://" + Application.persistentDataPath); break;
                case AccountRow.SignOutAction:
                    if (Services.TryGet<IAccountService>(out var acc) && acc.SignedIn) _ = acc.SignOutAsync();
                    break;
                case AccountRow.DeleteAction:
                {
                    var task = _account.PressDelete(Services.TryGet<IAccountService>(out var a) ? a : null);
                    Refresh();
                    if (task != null) _ = RefreshWhenDone(task);
                    break;
                }
                case "layout:edit":
                    Close();
                    Ui.Screen<MatchHud>(ScreenId.Match)?.OpenLayoutEditor();
                    break;
            }
        }

        // Awaiting resumes on Unity's main-thread context, so the rows can be rebuilt here.
        async System.Threading.Tasks.Task RefreshWhenDone(System.Threading.Tasks.Task<bool> task)
        {
            try { await task; }
            catch (System.Exception e) { Debug.LogWarning("[OTUKEN] account delete failed: " + e.GetType().Name); }
            if (Visible) Refresh();
        }

        // ---- key rebinding (9.3.2) ----

        void BuildKeys()
        {
            var actions = Ui.Input.Actions;
            const float rowW = 520f, pitch = 40f;
            float x = (W - rowW) * 0.5f, y = 0f;
            var hint = UiKit.Label(_content, T("keys_hint"), 12, UiPalette.Ash, TextAnchor.MiddleCenter);
            UiKit.Place(hint.rectTransform, x, y, rowW, 20f);
            y += 24f;
            foreach (var (action, key) in actions.Rebindable)
            {
                var a = action; string k = key;
                var label = UiKit.Label(_content, T(k), 15, UiPalette.Bone);
                UiKit.Place(label.rectTransform, x, y, rowW * 0.55f, pitch - 6f);
                var b = UiKit.Button(_content, GameActions.Keycap(a, k), null, size: 15);
                b.onClick.AddListener(() => StartRebind(a, k, b));
                UiKit.Place((RectTransform)b.transform, x + rowW * 0.58f, y, rowW * 0.42f, pitch - 6f);
                y += pitch;
            }
            var reset = UiKit.Button(_content, Up("keys_reset"), ResetKeys, size: 14);
            UiKit.Place((RectTransform)reset.transform, x, y + 6f, rowW, 34f);
        }

        void StartRebind(InputAction action, string rowKey, Button button)
        {
            CancelRebind();
            int index = GameActions.RebindIndex(action, rowKey);
            if (index < 0) return;
            UiKit.ButtonText(button).text = "…";
            Ui.Input.Actions.Map.Disable();
            _rebind = action.PerformInteractiveRebinding(index)
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Gamepad>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op => FinishRebind(true))
                .OnCancel(op => FinishRebind(false))
                .Start();
        }

        void FinishRebind(bool save)
        {
            _rebind?.Dispose();
            _rebind = null;
            var actions = Ui.Input.Actions;
            actions.Map.Enable();
            if (save)
            {
                string json = actions.SaveOverrides();
                Ui.ChangeSettings(s => s.KeyBindingsJson = json);
            }
            Refresh();
        }

        void CancelRebind()
        {
            if (_rebind == null) return;
            var op = _rebind;
            _rebind = null;
            op.Cancel();
            op.Dispose();
            Ui.Input.Actions.Map.Enable();
        }

        void ResetKeys()
        {
            CancelRebind();
            Ui.ChangeSettings(s => s.KeyBindingsJson = "");
            Refresh();
        }
    }
}
