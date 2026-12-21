using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Our own start-up splash (the Unity splash is off): the Ötüken logo (AppIcon/splash) centred on NIGHT over
    /// everything, held then faded out on unscaled time (<see cref="AppIcons.SplashAlpha"/>), then removed. It blocks
    /// clicks while visible. Skipped when the splash texture is not in the build.
    /// </summary>
    public sealed class SplashOverlay
    {
        RectTransform _root;
        readonly RectTransform _logo;
        readonly CanvasGroup _group;
        float _t;

        public bool Done => _root == null;

        public SplashOverlay(Transform canvas)
        {
            if (UiKit.AppSprite(AppIcons.Splash) == null) return;
            _root = UiKit.Stretch(UiKit.Node("Splash", canvas));
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            UiKit.Stretch(UiKit.Panel(_root, "Bg", UiPalette.Night).rectTransform);
            _logo = UiKit.Logo(_root, AppIcons.Splash).rectTransform;
            _root.SetAsLastSibling();
        }

        /// <summary>Centre the logo on a canvas of this virtual size.</summary>
        public void Layout(Vector2 canvas)
        {
            if (Done) return;
            float s = Mathf.Min(canvas.y * 0.75f, canvas.x * 0.75f, 560f);
            UiKit.Place(_logo, (canvas.x - s) * 0.5f, (canvas.y - s) * 0.5f, s, s);
        }

        public void Tick(float dt)
        {
            if (Done) return;
            _t += Mathf.Min(dt, 0.1f);   // a long first frame does not skip the splash
            float a = AppIcons.SplashAlpha(_t);
            _group.alpha = a;
            if (a <= 0f)
            {
                Object.Destroy(_root.gameObject);
                _root = null;
            }
        }
    }
}
