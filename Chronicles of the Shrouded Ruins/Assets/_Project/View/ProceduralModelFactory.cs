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
    /// Procedural custom Mesh generators for sculpted low-poly silhouettes (flared robes, conical hats, diamond blades, hollow torus halos, crescent slash waves).
    /// </summary>
    public static class ProceduralMeshLibrary
    {
        private static Mesh _crescentSlashMesh;
        private static Mesh _torusRingMesh;

        public static Mesh GetCrescentSlashMesh()
        {
            if (_crescentSlashMesh == null)
            {
                _crescentSlashMesh = CreateCrescentSlashMesh(22, 0.85f, 1.85f, 135f);
            }
            return _crescentSlashMesh;
        }

        public static Mesh GetTorusRingMesh()
        {
            if (_torusRingMesh == null)
            {
                _torusRingMesh = CreateTorusRingMesh(28, 8, 1.0f, 0.08f);
            }
            return _torusRingMesh;
        }

        public static Mesh CreateTaperedFrustumMesh(int sides, float bottomRadius, float topRadius, float height)
        {
            var mesh = new Mesh { name = "Proc_Frustum" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float halfH = height * 0.5f;

            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float cos = Mathf.Cos(a);
                float sin = Mathf.Sin(a);
                verts.Add(new Vector3(cos * bottomRadius, -halfH, sin * bottomRadius));
                verts.Add(new Vector3(cos * topRadius, halfH, sin * topRadius));
            }

            for (int i = 0; i < sides; i++)
            {
                int b0 = i * 2;
                int t0 = b0 + 1;
                int b1 = b0 + 2;
                int t1 = b0 + 3;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
            }

            // Bottom & Top Caps
            int bottomCenter = verts.Count;
            verts.Add(new Vector3(0f, -halfH, 0f));
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, halfH, 0f));

            for (int i = 0; i < sides; i++)
            {
                int b0 = i * 2;
                int b1 = b0 + 2;
                tris.Add(bottomCenter); tris.Add(b0); tris.Add(b1);

                int t0 = b0 + 1;
                int t1 = b0 + 3;
                tris.Add(topCenter); tris.Add(t1); tris.Add(t0);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateConicalHatMesh(int sides, float radius, float height)
        {
            var mesh = new Mesh { name = "Proc_ConicalHat" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            verts.Add(new Vector3(0f, height, 0f)); // Tip (index 0)
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }

            for (int i = 1; i <= sides; i++)
            {
                tris.Add(0); tris.Add(i + 1); tris.Add(i);
                // Underside so visible from below
                tris.Add(0); tris.Add(i); tris.Add(i + 1);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateSwordBladeMesh(float width, float thickness, float length)
        {
            var mesh = new Mesh { name = "Proc_SwordBlade" };
            float hw = width * 0.5f;
            float ht = thickness * 0.5f;
            float midY = length * 0.78f;

            var verts = new[]
            {
                // Base diamond (0..3)
                new Vector3(0f, 0f, ht),
                new Vector3(hw, 0f, 0f),
                new Vector3(0f, 0f, -ht),
                new Vector3(-hw, 0f, 0f),
                // Shoulder taper (4..7)
                new Vector3(0f, midY, ht * 0.7f),
                new Vector3(hw * 0.75f, midY, 0f),
                new Vector3(0f, midY, -ht * 0.7f),
                new Vector3(-hw * 0.75f, midY, 0f),
                // Tip (8)
                new Vector3(0f, length, 0f)
            };

            var tris = new[]
            {
                0,1,5, 0,5,4,
                1,2,6, 1,6,5,
                2,3,7, 2,7,6,
                3,0,4, 3,4,7,
                4,5,8, 5,6,8, 6,7,8, 7,4,8
            };

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateFlowingCloakMesh(float topWidth, float bottomWidth, float length)
        {
            var mesh = new Mesh { name = "Proc_Cloak" };
            float tw = topWidth * 0.5f;
            float bw = bottomWidth * 0.5f;
            float midW = Mathf.Lerp(tw, bw, 0.5f);

            var verts = new[]
            {
                new Vector3(-tw, 0f, 0f),
                new Vector3(0f, 0f, -0.04f),
                new Vector3(tw, 0f, 0f),

                new Vector3(-midW, -length * 0.5f, -0.10f),
                new Vector3(0f, -length * 0.5f, -0.16f),
                new Vector3(midW, -length * 0.5f, -0.10f),

                new Vector3(-bw, -length, -0.22f),
                new Vector3(0f, -length * 1.04f, -0.28f),
                new Vector3(bw, -length, -0.22f)
            };

            var tris = new[]
            {
                0,3,4, 0,4,1, 1,4,5, 1,5,2,
                3,6,7, 3,7,4, 4,7,8, 4,8,5,
                // Backfaces
                0,4,3, 0,1,4, 1,5,4, 1,2,5,
                3,7,6, 3,4,7, 4,8,7, 4,5,8
            };

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateTorusRingMesh(int radialSegments, int tubularSegments, float majorRadius, float minorRadius)
        {
            var mesh = new Mesh { name = "Proc_TorusRing" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int i = 0; i <= radialSegments; i++)
            {
                float u = (i / (float)radialSegments) * Mathf.PI * 2f;
                float cu = Mathf.Cos(u);
                float su = Mathf.Sin(u);
                for (int j = 0; j <= tubularSegments; j++)
                {
                    float v = (j / (float)tubularSegments) * Mathf.PI * 2f;
                    float cv = Mathf.Cos(v);
                    float sv = Mathf.Sin(v);
                    float x = (majorRadius + minorRadius * cv) * cu;
                    float y = minorRadius * sv;
                    float z = (majorRadius + minorRadius * cv) * su;
                    verts.Add(new Vector3(x, y, z));
                }
            }

            int stride = tubularSegments + 1;
            for (int i = 0; i < radialSegments; i++)
            {
                for (int j = 0; j < tubularSegments; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + (j + 1);
                    int d = i * stride + (j + 1);
                    tris.Add(a); tris.Add(b); tris.Add(d);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateCrescentSlashMesh(int segments, float innerRadius, float outerRadius, float arcDegrees)
        {
            var mesh = new Mesh { name = "Proc_CrescentSlash" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            float halfArc = arcDegrees * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = Mathf.Lerp(-halfArc, halfArc, t);
                float thicknessFactor = Mathf.Sin(t * Mathf.PI); // Razor sharp at tips, wide in center
                float rIn = Mathf.Lerp(outerRadius, innerRadius, thicknessFactor);
                float x = Mathf.Sin(a);
                float z = Mathf.Cos(a);
                verts.Add(new Vector3(x * rIn, 0f, z * rIn));
                verts.Add(new Vector3(x * outerRadius, 0.04f * thicknessFactor, z * outerRadius));
            }

            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                int o0 = i0 + 1;
                int i1 = i0 + 2;
                int o1 = i0 + 3;
                tris.Add(i0); tris.Add(o0); tris.Add(i1);
                tris.Add(i1); tris.Add(o0); tris.Add(o1);
                // Double-sided
                tris.Add(i0); tris.Add(i1); tris.Add(o0);
                tris.Add(i1); tris.Add(o1); tris.Add(o0);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Builds sculpted stylized low-poly characters, NPCs, and mythical beasts via pure C# code (zero external assets).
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
            Color swordGlow = trimGoldColor * 2.1f;

            // Hips & Flared Flowing Robe Skirt
            var hips = CreatePivot(root.transform, "Hips", new Vector3(0f, 0.88f, 0f));
            CreateCustomMeshPart(hips, "RobeSkirt",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.42f, 0.23f, 0.76f),
                new Vector3(0f, -0.36f, 0f), Vector3.one, primaryRobeColor * 0.88f, litShader);
            CreateCustomMeshPart(hips, "RobeHemTrim",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.44f, 0.41f, 0.08f),
                new Vector3(0f, -0.71f, 0f), Vector3.one, trimGoldColor, litShader, trimGoldColor * 0.7f);
            CreateCustomMeshPart(hips, "BronzeBelt",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.25f, 0.24f, 0.11f),
                new Vector3(0f, 0.02f, 0f), Vector3.one, trimGoldColor, litShader, trimGoldColor * 0.6f);

            // Legs
            var legL = CreatePivot(hips, "LegL", new Vector3(-0.13f, -0.05f, 0f));
            CreateCustomMeshPart(legL, "ThighL",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.08f, 0.10f, 0.72f),
                new Vector3(0f, -0.36f, 0f), Vector3.one, darkInk, litShader);
            CreatePart(legL, PrimitiveType.Cube, "BootL", new Vector3(0f, -0.75f, 0.05f), new Vector3(0.14f, 0.12f, 0.24f), trimGoldColor * 0.5f, litShader);

            var legR = CreatePivot(hips, "LegR", new Vector3(0.13f, -0.05f, 0f));
            CreateCustomMeshPart(legR, "ThighR",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.08f, 0.10f, 0.72f),
                new Vector3(0f, -0.36f, 0f), Vector3.one, darkInk, litShader);
            CreatePart(legR, PrimitiveType.Cube, "BootR", new Vector3(0f, -0.75f, 0.05f), new Vector3(0.14f, 0.12f, 0.24f), trimGoldColor * 0.5f, litShader);

            // Tapered Torso & Martial Pauldrons
            var torso = CreatePivot(hips, "Torso", new Vector3(0f, 0.08f, 0f));
            CreateCustomMeshPart(torso, "UpperRobe",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(10, 0.22f, 0.29f, 0.54f),
                new Vector3(0f, 0.26f, 0f), Vector3.one, primaryRobeColor, litShader);
            CreatePart(torso, PrimitiveType.Cube, "ChestPlate", new Vector3(0f, 0.30f, 0.12f), new Vector3(0.32f, 0.34f, 0.12f), trimGoldColor * 0.75f, litShader, trimGoldColor * 0.25f);
            CreateCustomMeshPart(torso, "PauldronL",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.18f, 0.10f, 0.14f),
                new Vector3(-0.32f, 0.45f, 0f), Vector3.one, trimGoldColor, litShader, trimGoldColor * 0.45f, new Vector3(0f, 0f, 24f));
            CreateCustomMeshPart(torso, "PauldronR",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.18f, 0.10f, 0.14f),
                new Vector3(0.32f, 0.45f, 0f), Vector3.one, trimGoldColor, litShader, trimGoldColor * 0.45f, new Vector3(0f, 0f, -24f));

            // Flowing Sculpted Cloak
            var cloakGo = CreateCustomMeshPart(torso, "BackCloak",
                ProceduralMeshLibrary.CreateFlowingCloakMesh(0.46f, 0.76f, 1.05f),
                new Vector3(0f, 0.48f, -0.18f), Vector3.one, primaryRobeColor * 0.70f, litShader);

            // Head & Hair / Conical Hat
            var head = CreatePivot(torso, "HeadPivot", new Vector3(0f, 0.56f, 0f));
            CreatePart(head, PrimitiveType.Sphere, "HeadMesh", new Vector3(0f, 0.14f, 0f), new Vector3(0.28f, 0.32f, 0.28f), skinColor, litShader);

            if (style == HumanoidStyle.ElderBambooHat)
            {
                CreateCustomMeshPart(head, "BambooHat",
                    ProceduralMeshLibrary.CreateConicalHatMesh(16, 0.52f, 0.22f),
                    new Vector3(0f, 0.22f, 0f), Vector3.one, new Color(0.60f, 0.48f, 0.26f), litShader);
                CreateCustomMeshPart(head, "WhiteBeard",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.02f, 0.08f, 0.30f),
                    new Vector3(0f, -0.04f, 0.13f), Vector3.one, new Color(0.92f, 0.92f, 0.95f), litShader);
            }
            else
            {
                CreatePart(head, PrimitiveType.Sphere, "HairCap", new Vector3(0f, 0.18f, -0.02f), new Vector3(0.30f, 0.28f, 0.30f), darkInk, litShader);
                CreateCustomMeshPart(head, "Ponytail",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.03f, 0.09f, 0.38f),
                    new Vector3(0f, 0.12f, -0.18f), Vector3.one, darkInk, litShader, null, new Vector3(26f, 0f, 0f));
                CreateCustomMeshPart(head, "HairCrown",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.07f, 0.09f, 0.08f),
                    new Vector3(0f, 0.34f, -0.02f), Vector3.one, trimGoldColor, litShader, trimGoldColor * 0.9f);
            }

            // Flared Martial Sleeves & Hands
            var armL = CreatePivot(torso, "ArmL", new Vector3(-0.33f, 0.42f, 0f));
            CreateCustomMeshPart(armL, "SleeveL",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.14f, 0.08f, 0.48f),
                new Vector3(0f, -0.24f, 0f), Vector3.one, primaryRobeColor * 0.95f, litShader);
            CreatePart(armL, PrimitiveType.Sphere, "HandL", new Vector3(0f, -0.50f, 0f), new Vector3(0.10f, 0.10f, 0.10f), skinColor, litShader);

            var armR = CreatePivot(torso, "ArmR", new Vector3(0.33f, 0.42f, 0f));
            CreateCustomMeshPart(armR, "SleeveR",
                ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.14f, 0.08f, 0.48f),
                new Vector3(0f, -0.24f, 0f), Vector3.one, primaryRobeColor * 0.95f, litShader);
            CreatePart(armR, PrimitiveType.Sphere, "HandR", new Vector3(0f, -0.50f, 0f), new Vector3(0.10f, 0.10f, 0.10f), skinColor, litShader);

            // Sculpted Spirit Sword or Bone Spear
            if (style == HumanoidStyle.CultivatorHero || style == HumanoidStyle.ScholarAzure || style == HumanoidStyle.YoungProdigy)
            {
                var sword = CreatePivot(armR, "SpiritSword", new Vector3(0f, -0.50f, 0.06f));
                sword.localRotation = Quaternion.Euler(78f, 0f, 0f);
                CreatePart(sword, PrimitiveType.Cylinder, "Hilt", new Vector3(0f, -0.10f, 0f), new Vector3(0.04f, 0.11f, 0.04f), darkInk, litShader);
                CreatePart(sword, PrimitiveType.Cube, "Guard", new Vector3(0f, 0.02f, 0f), new Vector3(0.22f, 0.04f, 0.06f), trimGoldColor, litShader, swordGlow);
                CreateCustomMeshPart(sword, "Blade",
                    ProceduralMeshLibrary.CreateSwordBladeMesh(0.10f, 0.03f, 1.15f),
                    new Vector3(0f, 0.04f, 0f), Vector3.one, new Color(0.95f, 0.90f, 0.72f), litShader, swordGlow);
            }
            else if (style == HumanoidStyle.HunterBronze)
            {
                var spear = CreatePivot(armR, "BoneSpear", new Vector3(0f, -0.48f, 0.06f));
                spear.localRotation = Quaternion.Euler(82f, 0f, 0f);
                CreatePart(spear, PrimitiveType.Cylinder, "Shaft", new Vector3(0f, 0.35f, 0f), new Vector3(0.04f, 0.95f, 0.04f), new Color(0.32f, 0.20f, 0.12f), litShader);
                CreateCustomMeshPart(spear, "SpearTip",
                    ProceduralMeshLibrary.CreateSwordBladeMesh(0.12f, 0.05f, 0.40f),
                    new Vector3(0f, 1.25f, 0f), Vector3.one, trimGoldColor, litShader, swordGlow);
            }

            // Hollow Glowing Torus Halo behind back
            Transform auraRing = null;
            if (withAuraRing)
            {
                var auraGo = CreateCustomMeshPart(torso, "SpiritAuraRing",
                    ProceduralMeshLibrary.GetTorusRingMesh(),
                    new Vector3(0f, 0.36f, -0.28f), new Vector3(0.55f, 0.55f, 0.55f),
                    trimGoldColor, litShader, trimGoldColor * 2.2f, new Vector3(90f, 0f, 0f));
                auraRing = auraGo.transform;
            }

            var anim = root.AddComponent<ProceduralActorAnimator>();
            anim.ConfigureHumanoid(torso, armL, armR, legL, legR, cloakGo.transform, auraRing);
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
                CreateCustomMeshPart(bodyPivot, "CoreTorso",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.45f, 0.68f, 1.05f),
                    new Vector3(0f, 0.18f, 0f), Vector3.one, new Color(0.24f, 0.24f, 0.27f), litShader);
                CreatePart(bodyPivot, PrimitiveType.Sphere, "RuneCore", new Vector3(0f, 0.24f, 0.46f), new Vector3(0.36f, 0.36f, 0.20f), new Color(0.25f, 0.85f, 1.0f), litShader, eyeGlow);
                CreateCustomMeshPart(bodyPivot, "GolemHead",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.30f, 0.24f, 0.44f),
                    new Vector3(0f, 0.88f, 0.10f), Vector3.one, new Color(0.20f, 0.20f, 0.24f), litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "GolemEyeVisor", new Vector3(0f, 0.90f, 0.34f), new Vector3(0.36f, 0.09f, 0.08f), Color.cyan, litShader, eyeGlow);

                var armL = CreatePivot(bodyPivot, "GolemArmL", new Vector3(-0.82f, 0.45f, 0f));
                CreateCustomMeshPart(armL, "FistL",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.28f, 0.20f, 0.92f),
                    new Vector3(0f, -0.45f, 0f), Vector3.one, new Color(0.28f, 0.27f, 0.30f), litShader);
                var armR = CreatePivot(bodyPivot, "GolemArmR", new Vector3(0.82f, 0.45f, 0f));
                CreateCustomMeshPart(armR, "FistR",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.28f, 0.20f, 0.92f),
                    new Vector3(0f, -0.45f, 0f), Vector3.one, new Color(0.28f, 0.27f, 0.30f), litShader);

                var runeRing = CreatePivot(bodyPivot, "FloatingStoneRing", new Vector3(0f, 0.35f, 0f));
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * 90f * Mathf.Deg2Rad;
                    CreateCustomMeshPart(runeRing, $"OrbitalRune_{i}",
                        ProceduralMeshLibrary.CreateSwordBladeMesh(0.20f, 0.12f, 0.48f),
                        new Vector3(Mathf.Cos(angle) * 1.15f, 0f, Mathf.Sin(angle) * 1.15f),
                        Vector3.one, new Color(0.28f, 0.78f, 0.95f), litShader, eyeGlow * 0.8f);
                }

                var anim = root.AddComponent<ProceduralActorAnimator>();
                anim.ConfigureBeast(bodyPivot, armL, armR, null, null, runeRing, null);
            }
            else if (archetype == BeastArchetype.WingedChimera)
            {
                CreateCustomMeshPart(bodyPivot, "ChimeraTorso",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.36f, 0.48f, 1.35f),
                    Vector3.zero, Vector3.one, bodyColor, litShader, null, new Vector3(90f, 0f, 0f));
                CreatePart(bodyPivot, PrimitiveType.Cube, "HornedHead", new Vector3(0f, 0.28f, 0.85f), new Vector3(0.46f, 0.40f, 0.54f), bodyColor * 1.18f, litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "Eyes", new Vector3(0f, 0.35f, 1.10f), new Vector3(0.36f, 0.08f, 0.08f), Color.red, litShader, eyeGlow);
                CreateCustomMeshPart(bodyPivot, "HornL",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.06f, 0.01f, 0.42f),
                    new Vector3(-0.18f, 0.56f, 0.75f), Vector3.one, boneColor, litShader, null, new Vector3(-25f, 0f, 18f));
                CreateCustomMeshPart(bodyPivot, "HornR",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.06f, 0.01f, 0.42f),
                    new Vector3(0.18f, 0.56f, 0.75f), Vector3.one, boneColor, litShader, null, new Vector3(-25f, 0f, -18f));

                var wingL = CreatePivot(bodyPivot, "WingL", new Vector3(-0.38f, 0.25f, 0.10f));
                CreatePart(wingL, PrimitiveType.Cube, "WingMembraneL", new Vector3(-0.65f, 0.12f, -0.08f), new Vector3(1.25f, 0.06f, 0.72f), bodyColor * 1.35f, litShader, eyeGlow * 0.25f, new Vector3(0f, 12f, 12f));

                var wingR = CreatePivot(bodyPivot, "WingR", new Vector3(0.38f, 0.25f, 0.10f));
                CreatePart(wingR, PrimitiveType.Cube, "WingMembraneR", new Vector3(0.65f, 0.12f, -0.08f), new Vector3(1.25f, 0.06f, 0.72f), bodyColor * 1.35f, litShader, eyeGlow * 0.25f, new Vector3(0f, -12f, -12f));

                var legL = CreatePivot(bodyPivot, "HindLegL", new Vector3(-0.28f, -0.25f, -0.25f));
                CreateCustomMeshPart(legL, "ClawL",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.08f, 0.14f, 0.76f),
                    new Vector3(0f, -0.35f, 0f), Vector3.one, bodyColor * 0.8f, litShader);
                var legR = CreatePivot(bodyPivot, "HindLegR", new Vector3(0.28f, -0.25f, -0.25f));
                CreateCustomMeshPart(legR, "ClawR",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.08f, 0.14f, 0.76f),
                    new Vector3(0f, -0.35f, 0f), Vector3.one, bodyColor * 0.8f, litShader);

                var tail = CreatePivot(bodyPivot, "Tail", new Vector3(0f, 0.05f, -0.72f));
                CreateCustomMeshPart(tail, "TailShaft",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.02f, 0.10f, 0.85f),
                    new Vector3(0f, 0.12f, -0.38f), Vector3.one, bodyColor * 1.1f, litShader, null, new Vector3(-70f, 0f, 0f));

                var anim = root.AddComponent<ProceduralActorAnimator>();
                anim.ConfigureBeast(bodyPivot, wingL, wingR, legL, legR, null, tail);
            }
            else
            {
                // Fanged Quadruped
                CreateCustomMeshPart(bodyPivot, "QuadTorso",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(8, 0.36f, 0.50f, 1.48f),
                    Vector3.zero, Vector3.one, bodyColor, litShader, null, new Vector3(90f, 0f, 0f));
                CreatePart(bodyPivot, PrimitiveType.Sphere, "Mane", new Vector3(0f, 0.18f, 0.45f), new Vector3(0.95f, 0.72f, 0.66f), bodyColor * 1.25f, litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "BeastHead", new Vector3(0f, 0.20f, 0.92f), new Vector3(0.54f, 0.46f, 0.56f), bodyColor * 1.15f, litShader);
                CreatePart(bodyPivot, PrimitiveType.Cube, "Eyes", new Vector3(0f, 0.30f, 1.18f), new Vector3(0.40f, 0.09f, 0.08f), Color.red, litShader, eyeGlow);
                CreateCustomMeshPart(bodyPivot, "FangL",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(5, 0.01f, 0.05f, 0.26f),
                    new Vector3(-0.18f, -0.02f, 1.18f), Vector3.one, boneColor, litShader, null, new Vector3(15f, 0f, 0f));
                CreateCustomMeshPart(bodyPivot, "FangR",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(5, 0.01f, 0.05f, 0.26f),
                    new Vector3(0.18f, -0.02f, 1.18f), Vector3.one, boneColor, litShader, null, new Vector3(15f, 0f, 0f));

                var legFL = CreatePivot(bodyPivot, "LegFL", new Vector3(-0.34f, -0.18f, 0.48f));
                CreateCustomMeshPart(legFL, "MeshFL", ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.08f, 0.14f, 0.76f), new Vector3(0f, -0.36f, 0f), Vector3.one, bodyColor * 0.85f, litShader);
                var legFR = CreatePivot(bodyPivot, "LegFR", new Vector3(0.34f, -0.18f, 0.48f));
                CreateCustomMeshPart(legFR, "MeshFR", ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.08f, 0.14f, 0.76f), new Vector3(0f, -0.36f, 0f), Vector3.one, bodyColor * 0.85f, litShader);
                var legBL = CreatePivot(bodyPivot, "LegBL", new Vector3(-0.34f, -0.18f, -0.52f));
                CreateCustomMeshPart(legBL, "MeshBL", ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.08f, 0.14f, 0.76f), new Vector3(0f, -0.36f, 0f), Vector3.one, bodyColor * 0.85f, litShader);
                var legBR = CreatePivot(bodyPivot, "LegBR", new Vector3(0.34f, -0.18f, -0.52f));
                CreateCustomMeshPart(legBR, "MeshBR", ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.08f, 0.14f, 0.76f), new Vector3(0f, -0.36f, 0f), Vector3.one, bodyColor * 0.85f, litShader);

                var tail = CreatePivot(bodyPivot, "Tail", new Vector3(0f, 0.12f, -0.75f));
                CreateCustomMeshPart(tail, "TailMesh",
                    ProceduralMeshLibrary.CreateTaperedFrustumMesh(6, 0.02f, 0.09f, 0.76f),
                    new Vector3(0f, 0.08f, -0.36f), Vector3.one, bodyColor * 1.1f, litShader, null, new Vector3(-68f, 0f, 0f));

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

        private static GameObject CreateCustomMeshPart(
            Transform parent,
            string name,
            Mesh mesh,
            Vector3 localPos,
            Vector3 scale,
            Color color,
            Shader shader,
            Color? emission = null,
            Vector3? euler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            ApplyMaterial(mr, color, shader, emission);
            return go;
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

            ApplyMaterial(go.GetComponent<Renderer>(), color, shader, emission);
            return go;
        }

        private static void ApplyMaterial(Renderer r, Color color, Shader shader, Color? emission)
        {
            if (r == null || shader == null) return;
            var mat = new Material(shader);
            mat.color = color;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            r.sharedMaterial = mat;
        }
    }

    /// <summary>
    /// Automatically replaces legacy capsule/cube placeholders in existing scenes at runtime startup.
    /// </summary>
    public static class RuntimeProceduralVisualBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void UpgradeLegacySceneVisuals()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var actors = Object.FindObjectsByType<EntityActorTag>(FindObjectsSortMode.None);
            foreach (var actor in actors)
            {
                if (actor == null) continue;
                Transform t = actor.transform;

                if (t.Find("RobeBody") != null)
                {
                    DisableLegacyParts(t, "RobeBody", "BronzeBelt", "Head", "HairCrown", "BackSpiritSword");
                    ProceduralModelFactory.BuildStylizedHumanoid(t, "Procedural_CultivatorHero", HumanoidStyle.CultivatorHero,
                        new Color(0.11f, 0.11f, 0.14f), new Color(0.85f, 0.68f, 0.26f), litShader, withAuraRing: true);
                }
                else if (t.Find("Robe") != null)
                {
                    DisableLegacyParts(t, "Robe", "Head");
                    HumanoidStyle style = actor.NpcKey switch
                    {
                        "npc_shiyunfeng" => HumanoidStyle.ElderBambooHat,
                        "npc_shilinhu" => HumanoidStyle.HunterBronze,
                        "npc_shihao" => HumanoidStyle.YoungProdigy,
                        "npc_yefan" => HumanoidStyle.ScholarAzure,
                        "npc_chufeng" => HumanoidStyle.CultivatorHero,
                        _ => HumanoidStyle.HunterBronze
                    };
                    ProceduralModelFactory.BuildStylizedHumanoid(t, $"Procedural_{t.name}", style,
                        new Color(0.24f, 0.30f, 0.42f), new Color(0.86f, 0.70f, 0.30f), litShader, withAuraRing: actor.RealmLevel >= 5);
                }
                else if (t.Find("ArmorTorso") != null)
                {
                    DisableLegacyParts(t, "ArmorTorso", "ShoulderPlates", "CrimsonVisor");
                    ProceduralModelFactory.BuildStylizedBeast(t, t.name, actor.RealmLevel, litShader);
                }
            }
        }

        private static void DisableLegacyParts(Transform parent, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var child = parent.Find(names[i]);
                if (child != null) Object.Destroy(child.gameObject);
            }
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
