using UnityEngine;

namespace Otuken.UI
{
    /// <summary>
    /// One code-built screen or panel: a full-canvas root that is shown or hidden by <see cref="UiRoot"/>.
    /// Screens rebuild their text on <see cref="Refresh"/> (language change, settings change, show).
    /// </summary>
    public abstract class UiScreen
    {
        protected readonly UiRoot Ui;
        public RectTransform Root { get; private set; }
        public bool Visible => Root != null && Root.gameObject.activeSelf;

        protected UiScreen(UiRoot ui, string name)
        {
            Ui = ui;
            Root = UiKit.Stretch(UiKit.Node(name, ui.ScreenLayer));
            Root.gameObject.SetActive(false);
        }

        /// <summary>Build the widgets once. Called right after construction.</summary>
        public abstract void Build();

        public virtual void Show()
        {
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            Refresh();
        }

        public virtual void Hide() => Root.gameObject.SetActive(false);

        /// <summary>Re-read text and state.</summary>
        public virtual void Refresh() { }

        /// <summary>Per frame while visible (unscaled time).</summary>
        public virtual void Tick(float dt) { }

        /// <summary>Virtual canvas width (height is always 720).</summary>
        protected float Vw => Ui.CanvasSize.x;
        protected float Vh => Ui.CanvasSize.y;
        protected Rect Safe => Ui.SafeRect;
        protected bool Touch => Ui.TouchMode;
        protected float Ts => Ui.TouchMode ? 1.3f : 1f;   // menu buttons ×1.3 in touch mode (8.1.7)

        protected static string T(string key) => UiText.T(key);
        protected static string T(string key, params object[] args) => UiText.T(key, args);
        protected static string Up(string key) => UiText.Upper(UiText.T(key));
    }
}
