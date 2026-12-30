using System;
using QuackQuack.Core.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace QuackQuack.Presentation.UI
{
    public sealed class GameplayHud : MonoBehaviour
    {
        [SerializeField] private Text healthLabel, breathLabel, statusLabel, timeLabel, terrainLabel, quackLabel;
        [SerializeField] private Image healthFill, breathFill;
        [SerializeField] private ResourceIconGraphic healthIcon, breathIcon;
        [SerializeField] private Image experienceFill;
        [SerializeField] private Text levelLabel;
        private Func<HudSnapshot> read;
        private int previousSecond = -1, previousLevel = -1;
        private bool visualsReady;
        private bool themed;
        private bool illustrated;
        private Image breathTrack;
        private Image recoveryMarker;
        private ResourceIconGraphic recoveryLock;
        private Color normalTrackColor,normalFillColor,normalIconColor;
        private float denialFlashStarted=float.NegativeInfinity;
        private const float DenialFlashSeconds=0.28f;
        private void Awake() {var skin=GetComponent<CartoonUiSkin>();themed=skin!=null;illustrated=skin!=null&&skin.Theme!=null&&skin.Theme.Illustrated;HideLegacyText();}
        public void Bind(Func<HudSnapshot> source)
        { read = source; previousLevel = previousSecond = -1; InitializeVisuals(); }
        public void Unbind() { read = null; ClearDenialFlash(); HideRecoveryIndicators(); }
        public void FlashBreathRecoveryDenied()
        {InitializeVisuals();denialFlashStarted=Time.unscaledTime;}
        private void LateUpdate()
        {
            if (read == null) return;
            Render(read());
        }

        public void Render(HudSnapshot value)
        {
            InitializeVisuals();
            healthFill.fillAmount = value.Health01;
            breathFill.fillAmount = value.Breath01;
            bool full = value.Capacity > 0 && value.Breath01 >= 1;
            breathFill.color = full ? new Color(0.98f, 0.84f, 0.32f) : new Color(0.29f, 0.78f, 0.86f);
            if (value.RecoveryLocked) breathFill.color = new Color(.48f,.59f,.61f);
            if (recoveryMarker != null)
            {
                recoveryMarker.enabled = recoveryLock.enabled = value.RecoveryLocked;
                var rect = recoveryMarker.rectTransform;
                rect.anchorMin = new Vector2(Mathf.Clamp01(value.RecoveryThreshold),0);
                rect.anchorMax = new Vector2(Mathf.Clamp01(value.RecoveryThreshold),1);
            }
            if (breathIcon != null) breathIcon.color = themed?(full?new Color(.57f,.31f,.045f):CartoonUiTheme.Teal):breathFill.color;
            normalFillColor=breathFill.color;if(breathIcon!=null)normalIconColor=breathIcon.color;
            float flash=Mathf.Clamp01(1-(Time.unscaledTime-denialFlashStarted)/DenialFlashSeconds);
            var red=new Color(1,0.12f,0.12f);
            breathFill.color=Color.Lerp(normalFillColor,red,flash);
            if(breathIcon!=null)breathIcon.color=Color.Lerp(normalIconColor,red,flash);
            // Tint the full track too: an exhausted (empty) fill must still warn.
            if(breathTrack!=null)breathTrack.color=Color.Lerp(normalTrackColor,new Color(red.r,red.g,red.b,normalTrackColor.a),flash);
            if(recoveryLock!=null)recoveryLock.color=Color.Lerp(new Color(1,.92f,.65f),red,flash);
            if (themed&&healthIcon!=null)healthIcon.color=new Color(.72f,.16f,.13f);
            if (quackLabel != null)
            {
                quackLabel.text = value.QuackState;
                quackLabel.color = illustrated ? new Color(1,.95f,.79f) : themed ? (value.QuackReady?CartoonUiTheme.Teal:CartoonUiTheme.Muted) :
                    value.QuackReady ? new Color(0.98f, 0.84f, 0.32f) : new Color(0.75f, 0.8f, 0.81f);
            }
            if (statusLabel != null) statusLabel.text = value.Status;
            if (experienceFill != null) experienceFill.fillAmount = value.Progress.Fraction;
            if (levelLabel != null && previousLevel != value.Progress.Level)
            { previousLevel = value.Progress.Level; levelLabel.text = $"NÍVEL {previousLevel}"; }
            int second = Math.Max(0, (int)value.Time);
            if (second != previousSecond)
            {
                timeLabel.text = $"{second / 60:00}:{second % 60:00}";
                previousSecond = second;
            }
        }
        private void HideLegacyText()
        {
            if (healthLabel != null) healthLabel.text = "";
            if (breathLabel != null) breathLabel.text = "";
            if (terrainLabel != null) terrainLabel.text = "";
            // Compatibility only for older scenes/fixtures; current scenes have no static footer.
            var controls = statusLabel != null ? statusLabel.transform.parent.Find("Controls") : null;
            if (controls != null && controls.TryGetComponent<Text>(out var text)) text.text = "";
        }
        private void InitializeVisuals()
        {
            if (visualsReady) return;
            HideLegacyText();
            healthIcon = EnsureIcon(healthIcon, healthLabel, ResourceIconKind.Health, new Color(0.91f, 0.37f, 0.4f));
            breathIcon = EnsureIcon(breathIcon, breathLabel, ResourceIconKind.Breath, new Color(0.29f, 0.78f, 0.86f));
            if (experienceFill == null || levelLabel == null) CreateProgressView();
            breathTrack=breathFill!=null&&breathFill.transform.parent!=null?breathFill.transform.parent.GetComponent<Image>():null;
            if(breathTrack!=null)normalTrackColor=breathTrack.color;
            EnsureRecoveryIndicators();
            if(breathFill!=null)normalFillColor=breathFill.color;if(breathIcon!=null)normalIconColor=breathIcon.color;
            visualsReady = true;
        }
        private void ClearDenialFlash()
        {
            denialFlashStarted=float.NegativeInfinity;
            if(!visualsReady)return;
            if(breathTrack!=null)breathTrack.color=normalTrackColor;
            if(breathFill!=null)breathFill.color=normalFillColor;
            if(breathIcon!=null)breathIcon.color=normalIconColor;
        }
        private void OnDisable(){ClearDenialFlash();HideRecoveryIndicators();}
        private void HideRecoveryIndicators()
        {if(recoveryMarker!=null)recoveryMarker.enabled=false;if(recoveryLock!=null)recoveryLock.enabled=false;}
        // One-time composition; also usable by the existing scene generator.
        public void EnsureRecoveryIndicators()
        {
            var track = breathFill != null ? breathFill.transform.parent : null;
            if (track == null || recoveryMarker != null) return;
            var marker = track.Find("Recovery threshold") as RectTransform;
            if(marker == null) marker=UiRect("Recovery threshold",track,new Vector2(.75f,0),new Vector2(.5f,.5f),Vector2.zero,new Vector2(3,0));
            marker.anchorMax=new Vector2(.75f,1); marker.offsetMin=new Vector2(-1.5f,0); marker.offsetMax=new Vector2(1.5f,0);
            recoveryMarker=marker.GetComponent<Image>()??marker.gameObject.AddComponent<Image>();
            recoveryMarker.color=new Color(1,.92f,.65f);recoveryMarker.raycastTarget=false;recoveryMarker.enabled=false;
            var icon = track.Find("Recovery lock") as RectTransform;
            if(icon == null) icon=UiRect("Recovery lock",track,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(4,0),new Vector2(18,18));
            recoveryLock=icon.GetComponent<ResourceIconGraphic>()??icon.gameObject.AddComponent<ResourceIconGraphic>();
            recoveryLock.Configure(ResourceIconKind.RecoveryLock,new Color(1,.92f,.65f));recoveryLock.enabled=false;
        }
        private static ResourceIconGraphic EnsureIcon(ResourceIconGraphic icon, Text legacy, ResourceIconKind kind, Color color)
        {
            if (icon == null && legacy != null)
            {
                var rect = UiRect(kind + " icon", legacy.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(24, 24));
                icon = rect.gameObject.AddComponent<ResourceIconGraphic>();
            }
            if (icon != null) icon.Configure(kind, color);
            return icon;
        }
        // One-time compatibility composition for existing scenes; serialized bindings take precedence.
        // Current authored scenes bind these fields; standalone fixtures retain this fallback.
        private void CreateProgressView()
        {
            var safe = healthFill != null ? healthFill.GetComponentInParent<SafeAreaController>() : null;
            var parent = safe != null ? safe.transform : transform;
            var panel = UiRect("Experience progress", parent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(420, 56));
            var background = panel.gameObject.AddComponent<Image>(); background.color = new Color(0.04f, 0.09f, 0.12f, 0.94f); background.raycastTarget = false;
            if (experienceFill == null)
            {
                var track = UiRect("Experience track", panel, Vector2.zero, Vector2.zero, new Vector2(16, 10), new Vector2(388, 10));
                var trackImage = track.gameObject.AddComponent<Image>(); trackImage.color = new Color(0.15f, 0.22f, 0.25f); trackImage.raycastTarget = false;
                var fill = UiRect("Experience fill", track, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(388, 10));
                experienceFill = fill.gameObject.AddComponent<Image>(); experienceFill.sprite = healthFill != null ? healthFill.sprite : null;
                experienceFill.type = Image.Type.Filled; experienceFill.fillMethod = Image.FillMethod.Horizontal;
                experienceFill.fillOrigin = 0; experienceFill.fillAmount = 0;
                experienceFill.color = new Color(0.98f, 0.84f, 0.32f); experienceFill.raycastTarget = false;
            }
            if (levelLabel == null)
            {
                var label = UiRect("Level", panel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(388, 24));
                levelLabel = label.gameObject.AddComponent<Text>();
                levelLabel.font = statusLabel != null && statusLabel.font != null ? statusLabel.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                levelLabel.fontSize = 19; levelLabel.color = new Color(0.98f, 0.94f, 0.8f); levelLabel.alignment = TextAnchor.MiddleCenter; levelLabel.raycastTarget = false;
            }
        }
        private static RectTransform UiRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot; rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }
        private void OnDestroy() { Unbind(); }
    }
}
