using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Engine;
using UnityEngine;

namespace ShroudedRuins.View
{
    /// <summary>
    /// Drives procedural idle breathing, locomotion limb/wing cycles, combat slashes, and hit-flash on articulated models.
    /// </summary>
    public sealed class ProceduralActorAnimator : MonoBehaviour
    {
        [SerializeField] private bool isBeast;
        [SerializeField] private Transform bodyPivot;
        [SerializeField] private Transform limbA;
        [SerializeField] private Transform limbB;
        [SerializeField] private Transform limbC;
        [SerializeField] private Transform limbD;
        [SerializeField] private Transform secondarySpin;
        [SerializeField] private Transform tailOrCloak;

        private EntityActorTag _actorTag;
        private float _planarSpeed;
        private CombatState _combatState;
        private float _phase;
        private float _hitFlashTimer;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        public void ConfigureHumanoid(Transform torso, Transform armL, Transform armR, Transform legL, Transform legR, Transform cloak, Transform auraRing)
        {
            isBeast = false;
            bodyPivot = torso;
            limbA = armL;
            limbB = armR;
            limbC = legL;
            limbD = legR;
            tailOrCloak = cloak;
            secondarySpin = auraRing;
        }

        public void ConfigureBeast(Transform body, Transform lA, Transform lB, Transform lC, Transform lD, Transform orbital, Transform tail)
        {
            isBeast = true;
            bodyPivot = body;
            limbA = lA;
            limbB = lB;
            limbC = lC;
            limbD = lD;
            secondarySpin = orbital;
            tailOrCloak = tail;
        }

        private void Awake()
        {
            _actorTag = GetComponentInParent<EntityActorTag>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            _phase = Random.Range(0f, 6.28f);
        }

        private void OnEnable()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Subscribe<LocomotionStateChangedEvent>(OnLocomotionChanged);
            ctx.Bus.Subscribe<CombatStateChangedEvent>(OnCombatStateChanged);
            ctx.Bus.Subscribe<HitResolvedEvent>(OnHitResolved);
        }

        private void OnDisable()
        {
            var ctx = GameRuntimeContext.Instance;
            if (ctx == null) return;
            ctx.Bus.Unsubscribe<LocomotionStateChangedEvent>(OnLocomotionChanged);
            ctx.Bus.Unsubscribe<CombatStateChangedEvent>(OnCombatStateChanged);
            ctx.Bus.Unsubscribe<HitResolvedEvent>(OnHitResolved);
        }

        private void OnLocomotionChanged(LocomotionStateChangedEvent evt)
        {
            if (_actorTag != null && evt.ActorId == _actorTag.Id)
            {
                _planarSpeed = evt.PlanarSpeed;
            }
        }

        private void OnCombatStateChanged(CombatStateChangedEvent evt)
        {
            if (_actorTag != null && evt.ActorId == _actorTag.Id)
            {
                _combatState = evt.NewState;
            }
        }

        private void OnHitResolved(HitResolvedEvent evt)
        {
            if (_actorTag != null && evt.TargetId == _actorTag.Id)
            {
                _hitFlashTimer = 0.18f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float speedFactor = Mathf.Clamp01(_planarSpeed / 6f);
            _phase += dt * Mathf.Lerp(2.2f, 10.5f, speedFactor);

            if (secondarySpin != null)
            {
                secondarySpin.Rotate(Vector3.up, dt * (isBeast ? 65f : 35f), Space.Self);
            }

            if (isBeast)
            {
                AnimateBeast(speedFactor);
            }
            else
            {
                AnimateHumanoid(speedFactor);
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= dt;
                ApplyHitFlash(_hitFlashTimer > 0f);
            }
        }

        private void AnimateHumanoid(float speedFactor)
        {
            float swing = Mathf.Sin(_phase) * 34f * speedFactor;
            float breath = Mathf.Sin(_phase * 0.6f) * 0.025f;

            if (bodyPivot != null)
            {
                float lean = _combatState == CombatState.Windup ? -16f :
                             _combatState == CombatState.Active ? 22f :
                             _combatState == CombatState.Staggered ? -24f : 7f * speedFactor;
                bodyPivot.localRotation = Quaternion.Euler(lean, 0f, 0f);
                bodyPivot.localPosition = new Vector3(0f, 0.08f + breath, 0f);
            }

            if (limbC != null) limbC.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (limbD != null) limbD.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (limbA != null)
            {
                float armLRot = _combatState == CombatState.Charging ? -75f : -swing * 0.85f;
                limbA.localRotation = Quaternion.Euler(armLRot, 0f, _combatState == CombatState.Charging ? 22f : 0f);
            }
            if (limbB != null)
            {
                float armRRot = _combatState switch
                {
                    CombatState.Charging => -105f,
                    CombatState.Windup => -145f,
                    CombatState.Active => 65f,
                    CombatState.Staggered => -35f,
                    _ => swing * 0.85f
                };
                limbB.localRotation = Quaternion.Euler(armRRot, 0f, 0f);
            }
            if (tailOrCloak != null)
            {
                tailOrCloak.localRotation = Quaternion.Euler(10f * speedFactor + Mathf.Sin(_phase) * 4f, 0f, 0f);
            }
        }

        private void AnimateBeast(float speedFactor)
        {
            float stride = Mathf.Sin(_phase) * Mathf.Lerp(8f, 32f, speedFactor);
            if (bodyPivot != null)
            {
                float lunge = _combatState == CombatState.Windup ? -14f :
                              _combatState == CombatState.Active ? 18f : 0f;
                bodyPivot.localRotation = Quaternion.Euler(lunge, 0f, Mathf.Sin(_phase * 0.5f) * 2.5f);
            }

            if (limbA != null) limbA.localRotation = Quaternion.Euler(stride, 0f, 0f);
            if (limbB != null) limbB.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            if (limbC != null) limbC.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            if (limbD != null) limbD.localRotation = Quaternion.Euler(stride, 0f, 0f);
            if (tailOrCloak != null) tailOrCloak.localRotation = Quaternion.Euler(0f, Mathf.Sin(_phase * 0.8f) * 18f, 0f);
        }

        private void ApplyHitFlash(bool active)
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                if (active)
                    _mpb.SetColor(EmissionColorProp, new Color(2.0f, 1.0f, 0.6f));
                else
                    _mpb.Clear();
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
