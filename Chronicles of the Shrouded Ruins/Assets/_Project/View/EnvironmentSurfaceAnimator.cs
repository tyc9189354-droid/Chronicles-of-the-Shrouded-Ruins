using UnityEngine;

namespace ShroudedRuins.View
{
    /// <summary>
    /// Animates UV scrolling and subtle emissive pulse for procedural URP Water & Lava surfaces.
    /// </summary>
    public sealed class EnvironmentSurfaceAnimator : MonoBehaviour
    {
        [SerializeField] private Vector2 uvScrollSpeed = new Vector2(0.03f, 0.02f);
        [SerializeField] private bool pulseEmission;
        [SerializeField] private Color baseEmission = new Color(1.0f, 0.35f, 0.05f);
        [SerializeField] private float pulseSpeed = 1.8f;

        private Renderer _renderer;
        private Material _matInstance;
        private Vector2 _offset;
        private static readonly int BaseMapProp = Shader.PropertyToID("_BaseMap");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        public void Configure(Vector2 scrollSpeed, bool shouldPulseEmission, Color emissionColor)
        {
            uvScrollSpeed = scrollSpeed;
            pulseEmission = shouldPulseEmission;
            baseEmission = emissionColor;
        }

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            if (_renderer != null)
            {
                _matInstance = _renderer.material;
            }
        }

        private void Update()
        {
            if (_matInstance == null) return;
            _offset += uvScrollSpeed * Time.deltaTime;
            if (_matInstance.HasProperty(BaseMapProp))
            {
                _matInstance.SetTextureOffset(BaseMapProp, _offset);
            }
            if (pulseEmission && _matInstance.HasProperty(EmissionColorProp))
            {
                float wave = 0.82f + 0.25f * Mathf.Sin(Time.time * pulseSpeed);
                _matInstance.SetColor(EmissionColorProp, baseEmission * wave);
            }
        }
    }
}
