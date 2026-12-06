using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Engine;
using UnityEngine;
using UnityEngine.UI;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.View
{
    /// <summary>
    /// World-space billboard overhead label showing enemy cultivation realm and live HP bar.
    /// Read-only on Core/Engine; zero reference to Systems.
    /// </summary>
    public sealed class EnemyOverheadTag : MonoBehaviour
    {
        [SerializeField] private EntityActorTag actorTag;
        [SerializeField] private CultivationPathType pathType = CultivationPathType.LuanGu;
        [SerializeField] private Vector3 offset = new Vector3(0f, 2.35f, 0f);

        private Transform _canvasTransform;
        private Text _realmText;
        private Text _hpText;
        private Image _hpFill;
        private float _currentHp;
        private float _maxHp;
        private Font _font;

        private void Start()
        {
            if (actorTag == null) actorTag = GetComponent<EntityActorTag>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            int realm = actorTag != null ? Mathf.Max(1, actorTag.RealmLevel) : 1;
            bool isNpc = actorTag != null && (actorTag.Role == ActorRole.Npc || actorTag.Role == ActorRole.LiuShen);
            _maxHp = isNpc ? (200f + realm * 65f) : (120f + realm * 45f);
            _currentHp = _maxHp;

            BuildWorldCanvas(realm, isNpc);

            var ctx = GameRuntimeContext.Instance;
            if (ctx != null)
            {
                ctx.Bus.Subscribe<EntityHealthChangedEvent>(OnHealthChanged);
                ctx.Bus.Subscribe<EntityDefeatedEvent>(OnDefeated);
                ctx.Bus.Subscribe<ActorRealmChangedEvent>(OnRealmChanged);
                ctx.Bus.Subscribe<NpcCriticallyInjuredEvent>(OnNpcCriticallyInjured);
                ctx.Bus.Subscribe<NpcHealingCompletedEvent>(OnNpcHealingCompleted);
            }
        }

        private void OnDestroy()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<EntityHealthChangedEvent>(OnHealthChanged);
            ctx.Bus.Unsubscribe<EntityDefeatedEvent>(OnDefeated);
            ctx.Bus.Unsubscribe<ActorRealmChangedEvent>(OnRealmChanged);
            ctx.Bus.Unsubscribe<NpcCriticallyInjuredEvent>(OnNpcCriticallyInjured);
            ctx.Bus.Unsubscribe<NpcHealingCompletedEvent>(OnNpcHealingCompleted);
        }

        private void LateUpdate()
        {
            if (_canvasTransform == null || Camera.main == null) return;
            _canvasTransform.rotation = Camera.main.transform.rotation;
        }

        private void OnHealthChanged(EntityHealthChangedEvent evt)
        {
            if (actorTag == null || evt.EntityId != actorTag.Id) return;
            _currentHp = evt.CurrentHealth;
            _maxHp = Mathf.Max(1f, evt.MaxHealth);
            RefreshHpVisual();
        }

        private void OnDefeated(EntityDefeatedEvent evt)
        {
            if (actorTag == null || evt.EntityId != actorTag.Id) return;
            _currentHp = 0f;
            RefreshHpVisual();
            if (_realmText != null) _realmText.text = "【已伏誅】";
        }

        private void OnNpcCriticallyInjured(NpcCriticallyInjuredEvent evt)
        {
            if (actorTag == null || evt.EntityId != actorTag.Id) return;
            _currentHp = evt.CurrentHealth;
            _maxHp = Mathf.Max(1f, evt.MaxHealth);
            RefreshHpVisual();
            if (_realmText != null)
            {
                string namePrefix = !string.IsNullOrEmpty(actorTag.DisplayName) ? $"{actorTag.DisplayName}\n" : string.Empty;
                _realmText.text = $"{namePrefix}【負傷回城療傷】";
            }
        }

        private void OnNpcHealingCompleted(NpcHealingCompletedEvent evt)
        {
            if (actorTag == null || evt.EntityId != actorTag.Id) return;
            _currentHp = evt.CurrentHealth;
            _maxHp = Mathf.Max(1f, evt.MaxHealth);
            RefreshHpVisual();
            if (_realmText != null)
            {
                string realmName = CultivationPathCatalog.GetRealmName(pathType, actorTag.RealmLevel);
                string namePrefix = !string.IsNullOrEmpty(actorTag.DisplayName) ? $"{actorTag.DisplayName}\n" : string.Empty;
                _realmText.text = $"{namePrefix}【{realmName}】";
            }
        }

        private void OnRealmChanged(ActorRealmChangedEvent evt)
        {
            if (actorTag == null || evt.EntityId != actorTag.Id || _realmText == null) return;
            bool isNpc = actorTag.Role == ActorRole.Npc || actorTag.Role == ActorRole.LiuShen;
            string realmName = (!isNpc && evt.NewRealmLevel == 0)
                ? "野獸・無境界"
                : CultivationPathCatalog.GetRealmName(pathType, evt.NewRealmLevel);
            string namePrefix = (isNpc && !string.IsNullOrEmpty(actorTag.DisplayName))
                ? $"{actorTag.DisplayName}\n"
                : string.Empty;
            _realmText.text = $"{namePrefix}【{realmName}】";
        }

        private void RefreshHpVisual()
        {
            if (_hpFill != null)
            {
                _hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_currentHp / _maxHp), 1f);
            }
            if (_hpText != null)
            {
                _hpText.text = $"{_currentHp:0} / {_maxHp:0}";
            }
        }

        private void BuildWorldCanvas(int realmLevel, bool isNpc)
        {
            var canvasGo = new GameObject("OverheadTag_Canvas");
            canvasGo.transform.SetParent(transform, false);
            canvasGo.transform.localPosition = offset;
            canvasGo.transform.localScale = Vector3.one * 0.012f;
            _canvasTransform = canvasGo.transform;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = canvas.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(240f, isNpc ? 86f : 68f);

            // Background
            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.055f, 0.05f, 0.85f);
            var outline = bgGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.84f, 0.68f, 0.36f, 1f);
            var bgRt = bgImg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            // Realm & Name Label
            string realmName = (!isNpc && realmLevel == 0)
                ? "野獸・無境界"
                : CultivationPathCatalog.GetRealmName(pathType, realmLevel);
            bool isFriendlyHighIqBeast = !isNpc && actorTag != null
                && actorTag.IntelligenceTier == BeastIntelligenceTier.HighIntelligence
                && actorTag.Disposition == DispositionAlignment.Friendly;
            bool isMaliciousNpc = isNpc && actorTag != null && actorTag.Disposition == DispositionAlignment.Malicious;
            var realmGo = new GameObject("RealmLabel");
            realmGo.transform.SetParent(bgGo.transform, false);
            _realmText = realmGo.AddComponent<Text>();
            _realmText.font = _font;
            _realmText.fontSize = isNpc ? 16 : 18;
            _realmText.color = isFriendlyHighIqBeast
                ? new Color(0.32f, 0.92f, 0.78f, 1f)
                : isMaliciousNpc
                    ? new Color(0.95f, 0.30f, 0.28f, 1f)
                    : new Color(0.92f, 0.76f, 0.38f, 1f);
            _realmText.alignment = TextAnchor.MiddleCenter;
            string roleBadge = isFriendlyHighIqBeast ? "[友善靈獸] " : isMaliciousNpc ? "[邪修] " : string.Empty;
            string namePrefix = (actorTag != null && !string.IsNullOrEmpty(actorTag.DisplayName))
                ? $"{roleBadge}{actorTag.DisplayName}\n"
                : string.Empty;
            _realmText.text = $"{namePrefix}【{realmName}】";
            var rRt = _realmText.rectTransform;
            rRt.anchorMin = new Vector2(0f, 0.5f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.offsetMin = new Vector2(4f, 0f);
            rRt.offsetMax = new Vector2(-4f, -2f);

            // HP Bar Background
            var hpBgGo = new GameObject("HpBg");
            hpBgGo.transform.SetParent(bgGo.transform, false);
            var hpBgImg = hpBgGo.AddComponent<Image>();
            hpBgImg.color = new Color(0.18f, 0.08f, 0.08f, 0.95f);
            var hpBgRt = hpBgImg.rectTransform;
            hpBgRt.anchorMin = new Vector2(0.06f, 0.12f);
            hpBgRt.anchorMax = new Vector2(0.94f, 0.46f);
            hpBgRt.offsetMin = Vector2.zero;
            hpBgRt.offsetMax = Vector2.zero;

            // HP Fill
            var hpFillGo = new GameObject("HpFill");
            hpFillGo.transform.SetParent(hpBgGo.transform, false);
            _hpFill = hpFillGo.AddComponent<Image>();
            _hpFill.color = new Color(0.82f, 0.22f, 0.18f, 1f);
            var fillRt = _hpFill.rectTransform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            // HP Text
            var hpTxtGo = new GameObject("HpText");
            hpTxtGo.transform.SetParent(hpBgGo.transform, false);
            _hpText = hpTxtGo.AddComponent<Text>();
            _hpText.font = _font;
            _hpText.fontSize = 14;
            _hpText.color = Color.white;
            _hpText.alignment = TextAnchor.MiddleCenter;
            var htRt = _hpText.rectTransform;
            htRt.anchorMin = Vector2.zero;
            htRt.anchorMax = Vector2.one;
            htRt.offsetMin = Vector2.zero;
            htRt.offsetMax = Vector2.zero;

            RefreshHpVisual();
        }
    }
}
