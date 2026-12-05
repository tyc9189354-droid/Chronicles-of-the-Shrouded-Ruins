using System.Collections.Generic;
using ShroudedRuins.Core;
using ShroudedRuins.Data;
using ShroudedRuins.Engine;
using UnityEngine;

namespace ShroudedRuins.View
{
    public enum HumanoidStyle
    {
        CultivatorHero,
        ElderBambooHat,
        YoungProdigy,
        ScholarAzure,
        HunterBronze
    }

    public enum BeastArchetype
    {
        FangedQuadruped,
        WingedChimera,
        RuneStoneGolem
    }

    /// <summary>
    /// Builds articulated stylized low-poly characters, NPCs, and mythical beasts via pure C# code (zero external assets).
    /// </summary>
    public static class ProceduralModelFactory
    {
        public static GameObject BuildStylizedHumanoid(
            Transform parent,
            string modelName,
            HumanoidStyle style,
            Color primaryRobeColor,
            Color trimGoldColor,
            Shader litShader,
            bool withAuraRing = true)
        {
            var root = new GameObject(modelName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;

            Color skinColor = new Color(0.84f, 0.72f, 0.62f);
            Color darkInk = new Color(0.08f, 0.08f, 0.10f);
            Color swordGlow = trimGoldColor * 1.8f;

            // Hips & Lower Robe Skirt
            var hips = CreatePivot(root.transform, "Hips", new Vector3(0f, 0.88f, 0f));
            CreatePart(hips, PrimitiveType.Cylinder, "RobeSkirt", new Vector3(0f, -0.34f, 0f), new Vector3(0.56f, 0.36f, 0.44f), primaryRobeColor * 0.85f, litShader);
            CreatePart(hips, PrimitiveType.Cube, "BronzeBelt", new Vector3(0f, 0.02f, 0f), new Vector3(0.54f, 0.12f, 0.38f), trimGoldColor, litShader, trimGoldColor * 0.55f);
            CreatePart(hips, PrimitiveType.Cube, "FrontSash", new Vector3(0f, -0.28f, 0.21f), new Vector3(0.18f, 0.48f, 0.05f), trimGoldColor * 0.9f, litShader);

            // Legs
            var legL = CreatePivot(hips, "LegL", new Vector3(-0.14f, -0.05f, 0f));
            CreatePart(legL, PrimitiveType.Capsule, "ThighL", new Vector3(0f, -0.35f, 0f), new Vector3(0.16f, 0.38f, 0.16f), darkInk, litShader);
            CreatePart(legL, PrimitiveType.Cube, "BootL", new Vector3(0f, -0.74f, 0.05f), new Vector3(0.16f, 0.14f, 0.24f), trimGoldColor * 0.45f, litShader);

            var legR = CreatePivot(hips, "LegR", new Vector3(0.14f, -0.05f, 0f));
            CreatePart(legR, PrimitiveType.Capsule, "ThighR", new Vector3(0f, -0.35f, 0f), new Vector3(0.16f, 0.38f, 0.16f), darkInk, litShader);
            CreatePart(legR, PrimitiveType.Cube, "BootR", new Vector3(0f, -0.74f, 0.05f), new Vector3(0.16f, 0.14f, 0.24f), trimGoldColor * 0.45f, litShader);

            // Spine & Chest
            var torso = CreatePivot(hips, "Torso", new Vector3(0f, 0.10f, 0f));
            CreatePart(torso, PrimitiveType.Cylinder, "UpperRobe", new Vector3(0f, 0.22f, 0f), new Vector3(0.52f, 0.26f, 0.34f), primaryRobeColor, litShader);
            CreatePart(torso, PrimitiveType.Cube, "ChestArmor", new Vector3(0f, 0.28f, 0.03f), new Vector3(0.46f, 0.30f, 0.30f), primaryRobeColor * 1.15f, litShader);
            CreatePart(torso, PrimitiveType.Cube, "PauldronL", new Vector3(-0.32f, 0.40f, 0f), new Vector3(0.22f, 0.12f, 0.26f), trimGoldColor, litShader, trimGoldColor * 0.35f, new Vector3(0f, 0f, 18f));
            CreatePart(torso, PrimitiveType.Cube, "PauldronR", new Vector3(0.32f, 0.40f, 0f), new Vector3(0.22f, 0.12f, 0.26f), trimGoldColor, litShader, trimGoldColor * 0.35f, new Vector3(0f, 0f, -18f));

            // Flowing Back Cloak
            var cloak = CreatePart(torso, PrimitiveType.Cube, "BackCloak", new Vector3(0f, -0.10f, -0.22f), new Vector3(0.48f, 0.85f, 0.04f), primaryRobeColor * 0.72f, litShader, null, new Vector3(8f, 0f, 0f));

            // Head & Hair / Hat
            var head = CreatePivot(torso, "HeadPivot", new Vector3(0f, 0.56f, 0f));
            CreatePart(head, PrimitiveType.Sphere, "HeadMesh", new Vector3(0f, 0.12f, 0f), new Vector3(0.30f, 0.34f, 0.30f), skinColor, litShader);
            CreatePart(head, PrimitiveType.Cube, "EyesBand", new Vector3(0f, 0.14f, 0.13f), new Vector3(0.18f, 0.04f, 0.05f), darkInk, litShader);

            if (style == HumanoidStyle.ElderBambooHat)
            {
                CreatePart(head, PrimitiveType.Cylinder, "BambooHatBrim", new Vector3(0f, 0.28f, 0f), new Vector3(0.85f, 0.03f, 0.85f), new Color(0.55f, 0.45f, 0.28f), litShader);
                CreatePart(head, PrimitiveType.Cylinder, "BambooHatCrown", new Vector3(0f, 0.34f, 0f), new Vector3(0.36f, 0.08f, 0.36f), new Color(0.48f, 0.38f, 0.22f), litShader);
                CreatePart(head, PrimitiveType.Cube, "WhiteBeard", new Vector3(0f, -0.04f, 0.14f), new Vector3(0.12f, 0.26f, 0.06f), new Color(0.90f, 0.90f, 0.92f), litShader);
            }
            else
            {
                CreatePart(head, PrimitiveType.Sphere, "HairBase", new Vector3(0f, 0.17f, -0.03f), new Vector3(0.32f, 0.30f, 0.32f), darkInk, litShader);
                CreatePart(head, PrimitiveType.Cylinder, "TopKnot", new Vector3(0f, 0.36f, -0.02f), new Vector3(0.10f, 0.09f, 0.10f), darkInk, litShader);
                CreatePart(head, PrimitiveType.Cube, "HairCrown", new Vector3(0f, 0.34f, -0.02f), new Vector3(0.13f, 0.06f, 0.13f), trimGoldColor, litShader, trimGoldColor * 0.7f);
            }

            // Arms & Spirit Weapon
            var armL = CreatePivot(torso, "ArmL", new Vector3(-0.33f, 0.36f, 0f));
            CreatePart(armL, PrimitiveType.Capsule, "SleeveL", new Vector3(0f, -0.24f, 0f), new Vector3(0.15f, 0.28f, 0.15f), primaryRobeColor * 0.95f, litShader);
            CreatePart(armL, PrimitiveType.Sphere, "HandL", new Vector3(0f, -0.48f, 0f), new Vector3(0.11f, 0.11f, 0.11f), skinColor, litShader);

            var armR = CreatePivot(torso, "ArmR", new Vector3(0.33f, 0.36f, 0f));
            CreatePart(armR, PrimitiveType.Capsule, "SleeveR", new Vector3(0f, -0.24f, 0f), new Vector3(0.15f, 0.28f, 0.15f), primaryRobeColor * 0.95f, litShader);
            CreatePart(armR, PrimitiveType.Sphere, "HandR", new Vector3(0f, -0.48f, 0f), new Vector3(0.11f, 0.11f, 0.11f), skinColor, litShader);

            // Weapon: Spirit Sword (for hero/scholars) or Spear/Axe
            if (style == HumanoidStyle.CultivatorHero || style == HumanoidStyle.ScholarAzure)
            {
                var sword = CreatePivot(armR, "SpiritSword", new Vector3(0f, -0.48f, 0.08f));
                sword.localRotation = Quaternion.Euler(78f, 0f, 0f);
                CreatePart(sword, PrimitiveType.Cube, "Hilt", new Vector3(0f, -0.10f, 0f), new Vector3(0.04f, 0.20f, 0.04f), darkInk, litShader);
                CreatePart(sword, PrimitiveType.Cube, "Guard", new Vector3(0f, 0.02f, 0f), new Vector3(0.18f, 0.04f, 0.06f), trimGoldColor, litShader, swordGlow);
                CreatePart(sword, PrimitiveType.Cube, "Blade", new Vector3(0f, 0.56f, 0f), new Vector3(0.06f, 1.05f, 0.02f), new Color(0.95f, 0.88f, 0.65f), litShader, swordGlow);
            }
            else if (style == HumanoidStyle.HunterBronze)
            {
                var spear = CreatePivot(armR, "BoneSpear", new Vector3(0f, -0.45f, 0.06f));
                spear.localRotation = Quaternion.Euler(82f, 0f, 0f);
                CreatePart(spear, PrimitiveType.Cylinder, "Shaft", new Vector3(0f, 0.35f, 0f), new Vector3(0.04f, 0.95f, 0.04f), new Color(0.32f, 0.20f, 0.12f), litShader);
                CreatePart(spear, PrimitiveType.Cube, "SpearTip", new Vector3(0f, 1.32f, 0f), new Vector3(0.08f, 0.28f, 0.03f), trimGoldColor, litShader, swordGlow);
            }

            // Floating Spirit Aura Ring behind back
            Transform auraRing = null;
            if (withAuraRing)
            {
                var auraGo = CreatePart(torso, PrimitiveType.Cylinder, "SpiritAuraRing", new Vector3(0f, 0.32f, -0.28f), new Vector3(0.95f, 0.02f, 0.95f), trimGoldColor, litShader, trimGoldColor * 1.4f, new Vector3(90f, 0f, 0f));
                auraRing = auraGo.transform;
            }

            var anim = root.AddComponent<ProceduralActorAnimator>();
            anim.ConfigureHumanoid(torso, armL, armR, legL, legR, cloak.transform, auraRing);
            return root;
        }

        public static GameObject BuildStylizedBeast(
            Transform parent,
            string beastName,
            int realmLevel,
            Shader litShader)
        {
            BeastArchetype archetype = DetermineBeastArchetype(beastName, realmLevel);
            var root = new GameObject($"ProceduralBeast_{archetype}");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, -0.95f, 0f);

            Color bodyColor = Color.Lerp(new Color(0.24f, 0.16f, 0.14f), new Color(0.52f, 0.14f, 0.20f), Mathf.Clamp01(realmLevel / 10f));
            Color boneColor = new Color(0.86f, 0.80f, 0.68f);
            Color eyeGlow = archetype == BeastArchetype.RuneStoneGolem
                ? new Color(0.30f, 0.85f, 1.0f) * 3.0f
                : new Color(1.0f, 0.24f, 0.12f) * 3.0f;

            var bodyPivot = CreatePivot(root.transform, "BeastBody", new Vector3(0f, 0.95f, 0f));

            if (archetype == BeastArchetype.RuneStoneGolem)
            {
                CreatePart(bodyPivot, PrimitiveType.Cube, "CoreTorso", new Vector3(0f, 0.18f, 0f), new Vector3(1.15f, 1.05f, 0.85f), new Color(0.24f, 0.24f, 0.27f), litShader);
                CreatePart(bodyPivot, PrimitiveType.Sphere, "RuneCore", new Vector3(0f, 0.20f, 0.42f), new Vector3(0.36f, 0.36f, 0.20f), new Color(0.25f, 0.85f, 1.0f), litShader, eyeGlow);
                CreatePart(bodyPivot, PrimitiveType.Cube, "GolemHead", new Vector3(0f, 0.88f, 0.10f), new Vector3(0.55f, 0.45f, 0.50f), new Color(0.20f, 0.20f, 0.24f), litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "GolemEyeVisor", new Vector3(0f, 0.90f, 0.36f), new Vector3(0.38f, 0.10f, 0.08f), Color.cyan, litShader, eyeGlow);

                var armL = CreatePivot(bodyPivot, "GolemArmL", new Vector3(-0.82f, 0.45f, 0f));
                CreatePart(armL, PrimitiveType.Cube, "FistL", new Vector3(0f, -0.45f, 0f), new Vector3(0.42f, 0.95f, 0.42f), new Color(0.28f, 0.27f, 0.30f), litShader);
                var armR = CreatePivot(bodyPivot, "GolemArmR", new Vector3(0.82f, 0.45f, 0f));
                CreatePart(armR, PrimitiveType.Cube, "FistR", new Vector3(0f, -0.45f, 0f), new Vector3(0.42f, 0.95f, 0.42f), new Color(0.28f, 0.27f, 0.30f), litShader);

                var runeRing = CreatePivot(bodyPivot, "FloatingStoneRing", new Vector3(0f, 0.35f, 0f));
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * 90f * Mathf.Deg2Rad;
                    CreatePart(runeRing, PrimitiveType.Cube, $"OrbitalRune_{i}",
                        new Vector3(Mathf.Cos(angle) * 1.15f, 0.15f, Mathf.Sin(angle) * 1.15f),
                        new Vector3(0.18f, 0.34f, 0.18f), new Color(0.28f, 0.78f, 0.95f), litShader, eyeGlow * 0.7f);
                }

                var anim = root.AddComponent<ProceduralActorAnimator>();
                anim.ConfigureBeast(bodyPivot, armL, armR, null, null, runeRing, null);
            }
            else if (archetype == BeastArchetype.WingedChimera)
            {
                CreatePart(bodyPivot, PrimitiveType.Capsule, "ChimeraTorso", Vector3.zero, new Vector3(0.82f, 0.78f, 1.35f), bodyColor, litShader, null, new Vector3(90f, 0f, 0f));
                CreatePart(bodyPivot, PrimitiveType.Cube, "HornedHead", new Vector3(0f, 0.28f, 0.85f), new Vector3(0.48f, 0.42f, 0.56f), bodyColor * 1.18f, litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "Eyes", new Vector3(0f, 0.35f, 1.12f), new Vector3(0.36f, 0.09f, 0.08f), Color.red, litShader, eyeGlow);
                CreatePart(bodyPivot, PrimitiveType.Cube, "HornL", new Vector3(-0.18f, 0.56f, 0.75f), new Vector3(0.08f, 0.38f, 0.08f), boneColor, litShader, null, new Vector3(-25f, 0f, 18f));
                CreatePart(bodyPivot, PrimitiveType.Cube, "HornR", new Vector3(0.18f, 0.56f, 0.75f), new Vector3(0.08f, 0.38f, 0.08f), boneColor, litShader, null, new Vector3(-25f, 0f, -18f));

                var wingL = CreatePivot(bodyPivot, "WingL", new Vector3(-0.38f, 0.25f, 0.10f));
                CreatePart(wingL, PrimitiveType.Cube, "WingMembraneL", new Vector3(-0.65f, 0.12f, -0.08f), new Vector3(1.25f, 0.06f, 0.72f), bodyColor * 1.35f, litShader, eyeGlow * 0.25f, new Vector3(0f, 12f, 12f));

                var wingR = CreatePivot(bodyPivot, "WingR", new Vector3(0.38f, 0.25f, 0.10f));
                CreatePart(wingR, PrimitiveType.Cube, "WingMembraneR", new Vector3(0.65f, 0.12f, -0.08f), new Vector3(1.25f, 0.06f, 0.72f), bodyColor * 1.35f, litShader, eyeGlow * 0.25f, new Vector3(0f, -12f, -12f));

                var legL = CreatePivot(bodyPivot, "HindLegL", new Vector3(-0.28f, -0.25f, -0.25f));
                CreatePart(legL, PrimitiveType.Capsule, "ClawL", new Vector3(0f, -0.35f, 0f), new Vector3(0.18f, 0.38f, 0.18f), bodyColor * 0.8f, litShader);
                var legR = CreatePivot(bodyPivot, "HindLegR", new Vector3(0.28f, -0.25f, -0.25f));
                CreatePart(legR, PrimitiveType.Capsule, "ClawR", new Vector3(0f, -0.35f, 0f), new Vector3(0.18f, 0.38f, 0.18f), bodyColor * 0.8f, litShader);

                var tail = CreatePivot(bodyPivot, "Tail", new Vector3(0f, 0.05f, -0.72f));
                CreatePart(tail, PrimitiveType.Cube, "TailShaft", new Vector3(0f, 0.12f, -0.38f), new Vector3(0.14f, 0.14f, 0.82f), bodyColor * 1.1f, litShader, null, new Vector3(20f, 0f, 0f));

                var anim = root.AddComponent<ProceduralActorAnimator>();
                anim.ConfigureBeast(bodyPivot, wingL, wingR, legL, legR, null, tail);
            }
            else
            {
                // Fanged Quadruped
                CreatePart(bodyPivot, PrimitiveType.Cube, "QuadTorso", Vector3.zero, new Vector3(0.84f, 0.68f, 1.48f), bodyColor, litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "Mane", new Vector3(0f, 0.22f, 0.45f), new Vector3(0.98f, 0.56f, 0.56f), bodyColor * 1.25f, litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "BeastHead", new Vector3(0f, 0.20f, 0.92f), new Vector3(0.56f, 0.48f, 0.58f), bodyColor * 1.15f, litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "Eyes", new Vector3(0f, 0.30f, 1.20f), new Vector3(0.40f, 0.10f, 0.08f), Color.red, litShader, eyeGlow);
                CreatePart(bodyPivot, PrimitiveType.Cube, "FangL", new Vector3(-0.18f, -0.02f, 1.18f), new Vector3(0.07f, 0.24f, 0.07f), boneColor, litShader, null, new Vector3(15f, 0f, 0f));
                CreatePart(bodyPivot, PrimitiveType.Cube, "FangR", new Vector3(0.18f, -0.02f, 1.18f), new Vector3(0.07f, 0.24f, 0.07f), boneColor, litShader, null, new Vector3(15f, 0f, 0f));
                CreatePart(bodyPivot, PrimitiveType.Cube, "DorsalSpine1", new Vector3(0f, 0.45f, 0.05f), new Vector3(0.10f, 0.28f, 0.20f), boneColor, litShader, null, new Vector3(-25f, 0f, 0f));
                CreatePart(bodyPivot, PrimitiveType.Cube, "DorsalSpine2", new Vector3(0f, 0.42f, -0.35f), new Vector3(0.08f, 0.24f, 0.18f), boneColor, litShader, null, new Vector3(-25f, 0f, 0f));

                var legFL = CreatePivot(bodyPivot, "LegFL", new Vector3(-0.34f, -0.18f, 0.48f));
                CreatePart(legFL, PrimitiveType.Cube, "MeshFL", new Vector3(0f, -0.36f, 0f), new Vector3(0.22f, 0.76f, 0.22f), bodyColor * 0.85f, litShader);
                var legFR = CreatePivot(bodyPivot, "LegFR", new Vector3(0.34f, -0.18f, 0.48f));
                CreatePart(legFR, PrimitiveType.Cube, "MeshFR", new Vector3(0f, -0.36f, 0f), new Vector3(0.22f, 0.76f, 0.22f), bodyColor * 0.85f, litShader);
                var legBL = CreatePivot(bodyPivot, "LegBL", new Vector3(-0.34f, -0.18f, -0.52f));
                CreatePart(legBL, PrimitiveType.Cube, "MeshBL", new Vector3(0f, -0.36f, 0f), new Vector3(0.22f, 0.76f, 0.22f), bodyColor * 0.85f, litShader);
                var legBR = CreatePivot(bodyPivot, "LegBR", new Vector3(0.34f, -0.18f, -0.52f));
                CreatePart(legBR, PrimitiveType.Cube, "MeshBR", new Vector3(0f, -0.36f, 0f), new Vector3(0.22f, 0.76f, 0.22f), bodyColor * 0.85f, litShader);

                var tail = CreatePivot(bodyPivot, "Tail", new Vector3(0f, 0.12f, -0.75f));
                CreatePart(tail, PrimitiveType.Cube, "TailMesh", new Vector3(0f, 0.08f, -0.36f), new Vector3(0.14f, 0.14f, 0.74f), bodyColor * 1.1f, litShader, null, new Vector3(22f, 0f, 0f));

                var anim = root.AddComponent<ProceduralActorAnimator>();
                anim.ConfigureBeast(bodyPivot, legFL, legFR, legBL, legBR, null, tail);
            }

            return root;
        }

        private static BeastArchetype DetermineBeastArchetype(string beastName, int realmLevel)
        {
            if (!string.IsNullOrEmpty(beastName))
            {
                if (beastName.Contains("翼") || beastName.Contains("禽") || beastName.Contains("鳳") || beastName.Contains("鵬"))
                    return BeastArchetype.WingedChimera;
                if (beastName.Contains("傀儡") || beastName.Contains("石") || beastName.Contains("魔猿"))
                    return BeastArchetype.RuneStoneGolem;
            }
            return realmLevel >= 8 ? BeastArchetype.RuneStoneGolem : BeastArchetype.FangedQuadruped;
        }

        private static Transform CreatePivot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject CreatePart(
            Transform parent,
            PrimitiveType type,
            string name,
            Vector3 localPos,
            Vector3 scale,
            Color color,
            Shader shader,
            Color? emission = null,
            Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);

            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }

            var r = go.GetComponent<Renderer>();
            if (r != null && shader != null)
            {
                var mat = new Material(shader);
                mat.color = color;
                if (emission.HasValue)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission.Value);
                }
                r.sharedMaterial = mat;
            }
            return go;
        }
    }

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
                _hitFlashTimer = 0.16f;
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
                float lean = _combatState == CombatState.Windup ? -14f :
                             _combatState == CombatState.Active ? 18f :
                             _combatState == CombatState.Staggered ? -20f : 6f * speedFactor;
                bodyPivot.localRotation = Quaternion.Euler(lean, 0f, 0f);
                bodyPivot.localPosition = new Vector3(0f, 0.10f + breath, 0f);
            }

            if (limbC != null) limbC.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (limbD != null) limbD.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (limbA != null)
            {
                float armLRot = _combatState == CombatState.Charging ? -70f : -swing * 0.85f;
                limbA.localRotation = Quaternion.Euler(armLRot, 0f, _combatState == CombatState.Charging ? 20f : 0f);
            }
            if (limbB != null)
            {
                float armRRot = _combatState switch
                {
                    CombatState.Charging => -95f,
                    CombatState.Windup => -135f,
                    CombatState.Active => 55f,
                    CombatState.Staggered => -35f,
                    _ => swing * 0.85f
                };
                limbB.localRotation = Quaternion.Euler(armRRot, 0f, 0f);
            }
            if (tailOrCloak != null)
            {
                tailOrCloak.localRotation = Quaternion.Euler(8f + 16f * speedFactor + Mathf.Sin(_phase) * 5f, 0f, 0f);
            }
        }

        private void AnimateBeast(float speedFactor)
        {
            float stride = Mathf.Sin(_phase) * Mathf.Lerp(8f, 32f, speedFactor);
            if (bodyPivot != null)
            {
                float lunge = _combatState == CombatState.Windup ? -12f :
                              _combatState == CombatState.Active ? 16f : 0f;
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
                    _mpb.SetColor(EmissionColorProp, new Color(1.8f, 0.9f, 0.6f));
                else
                    _mpb.Clear();
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
