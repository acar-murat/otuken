using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// HERO | K | D | DAMAGE | HEALING table at 0 / .5 / .6 / .7 / .85 of the width, 26 px rows with a 3 px team
    /// bar, token, name (gold "(you)") and hero name (SPEC 8.2.22). Used by the end screen and the Tab scoreboard.
    /// </summary>
    public sealed class ScoreboardView
    {
        static readonly float[] Cols = { 0f, 0.5f, 0.6f, 0.7f, 0.85f };
        static readonly string[] Heads = { "col_hero", "col_k", "col_d", "col_dmg", "col_heal" };
        readonly RectTransform _root;
        readonly List<ScoreRow> _rows = new List<ScoreRow>();

        public RectTransform Rect => _root;

        public ScoreboardView(Transform parent) { _root = UiKit.Node("Scoreboard", parent); }

        public void Show(IUnitQuery units, GameMode mode, int localTeam, float width)
        {
            ScoreboardLogic.Collect(units, _rows);
            ScoreboardLogic.Sort(_rows, mode);
            for (int i = _root.childCount - 1; i >= 0; i--) Object.Destroy(_root.GetChild(i).gameObject);
            _root.sizeDelta = new Vector2(width, 22f + _rows.Count * 28f);
            for (int c = 0; c < Cols.Length; c++)
            {
                var h = UiKit.Label(_root, UiText.Upper(UiText.T(Heads[c])), 11, UiPalette.Ash, c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, true);
                UiKit.Place(h.rectTransform, Cols[c] * width + (c == 0 ? 40f : 0f), 0f, c == 0 ? width * 0.5f - 40f : width * 0.12f, 18f);
            }
            var roster = HeroRoster.Load();
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                float y = 22f + i * 28f;
                var bg = UiKit.Panel(_root, "Row", r.Mine ? UiPalette.Felt2 : UiPalette.WithAlpha(UiPalette.Felt, 0.6f), false);
                UiKit.Place(bg.rectTransform, 0f, y, width, 26f);
                var bar = UiKit.Panel(bg.transform, "Team", mode == GameMode.Ffa ? (r.Mine ? UiPalette.Team0 : UiPalette.Team1) : UiPalette.Team(r.Team, localTeam), false);
                UiKit.Place(bar.rectTransform, 0f, 0f, 3f, 26f);
                var hero = roster.Find(r.HeroKey);
                var token = UiKit.Circle(bg.transform, "Token", hero != null ? hero.Color : Color.white);
                UiKit.Place(token.rectTransform, 10f, 3f, 20f, 20f);
                string you = r.Mine ? " <color=#E8B54A><b>(" + UiText.T("you_lower") + ")</b></color>" : "";
                string heroName = hero != null ? hero.Stats.DisplayName : r.HeroKey;
                var name = UiKit.Label(bg.transform, r.Name + you + "  <size=11><color=#8C9EA1>" + heroName + "</color></size>", 14, UiPalette.Bone);
                UiKit.Place(name.rectTransform, 40f, 0f, width * 0.5f - 40f, 26f);
                string[] vals = { r.Kills.ToString(), r.Deaths.ToString(), Mathf.RoundToInt(r.Dealt).ToString(), Mathf.RoundToInt(r.Healed).ToString() };
                for (int c = 1; c < Cols.Length; c++)
                {
                    var v = UiKit.Label(bg.transform, vals[c - 1], 14, UiPalette.Bone, TextAnchor.MiddleCenter, c <= 2);
                    UiKit.Place(v.rectTransform, Cols[c] * width, 0f, width * 0.12f, 26f);
                }
            }
        }
    }
}
