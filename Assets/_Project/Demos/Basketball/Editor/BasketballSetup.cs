using System.Collections.Generic;
using CardboardXR.Demos;
using CardboardXR.Demos.Basketball;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ProjectBootstrap
{
    // Kept for recovery, but deliberately disabled: Flight Simulator replaces Basketball in the
    // product catalog. Making the setup abstract stops DemoScenes from adding it back automatically.
    class BasketballSetup : DemoSetup
    {
        const float FloorY = -DemoAssets.EyeHeight;
        const float RimZ = 3.05f;

        public override string Name => "Basketball";
        public override int Order => 18;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "basketball",
            Title = "Basketball",
            Description = "Pinch a ball, swing your hand and open your fingers to shoot. Physical rim, backboard and swept-path scoring keep fast shots fair.",
            Tagline = "Grab, release and shoot with your hand",
            Icon = "sports_basketball",
            Tint = new Color(0.95f, 0.42f, 0.08f),
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var floorMaterial = StereoBuilder.CreateMaterial("Court Wood", lit, new Color(0.48f, 0.25f, 0.10f), null, 1f, folder);
            var wallMaterial = StereoBuilder.CreateMaterial("Court Walls", lit, new Color(0.11f, 0.14f, 0.20f), null, 1f, folder);
            var lineMaterial = StereoBuilder.CreateMaterial("Court Lines", lit, new Color(0.94f, 0.94f, 0.90f), null, 1f, folder);
            var orange = StereoBuilder.CreateMaterial("Basketball Orange", lit, new Color(0.88f, 0.25f, 0.035f), null, 1f, folder);
            var rimMaterial = StereoBuilder.CreateMaterial("Rim Orange", lit, new Color(0.95f, 0.24f, 0.025f), null, 1f, folder);
            var boardMaterial = StereoBuilder.CreateMaterial("Backboard", lit, new Color(0.82f, 0.88f, 0.94f), null, 1f, folder);
            var dark = StereoBuilder.CreateMaterial("Hoop Support", lit, new Color(0.055f, 0.07f, 0.09f), null, 1f, folder);

            var environment = DemoAssets.Environment().transform;
            Box("Court Floor", environment, new Vector3(0f, FloorY - 0.075f, 0f), new Vector3(6f, 0.15f, 8f), floorMaterial, true);
            Box("Hoop Wall", environment, new Vector3(0f, FloorY + 2f, 4f), new Vector3(6f, 4f, 0.15f), wallMaterial, true);
            Box("Left Ball Barrier", environment, new Vector3(-3f, FloorY + 0.6f, 0f), new Vector3(0.15f, 1.2f, 8f), wallMaterial, true);
            Box("Right Ball Barrier", environment, new Vector3(3f, FloorY + 0.6f, 0f), new Vector3(0.15f, 1.2f, 8f), wallMaterial, true);

            // A clear center line and key make distance readable without putting visual noise behind
            // the rim. The rear remains open as the 2.4 m arrival and recovery apron.
            Box("Center Shooting Line", environment, new Vector3(0f, FloorY + 0.006f, -0.35f), new Vector3(0.035f, 0.012f, 5.9f), lineMaterial, false);
            Box("Free Throw Line", environment, new Vector3(0f, FloorY + 0.007f, 0.55f), new Vector3(2.4f, 0.014f, 0.035f), lineMaterial, false);
            Box("Key Left", environment, new Vector3(-1.2f, FloorY + 0.007f, 2.25f), new Vector3(0.035f, 0.014f, 3.4f), lineMaterial, false);
            Box("Key Right", environment, new Vector3(1.2f, FloorY + 0.007f, 2.25f), new Vector3(0.035f, 0.014f, 3.4f), lineMaterial, false);

            var rimY = FloorY + BasketballRules.RimHeight;
            Box("Backboard", environment, new Vector3(0f, rimY + 0.42f, 3.43f), new Vector3(1.8f, 1.05f, 0.06f), boardMaterial, true);
            Box("Support Post", environment, new Vector3(0f, FloorY + 1.35f, 3.78f), new Vector3(0.16f, 2.7f, 0.16f), dark, true);
            Box("Support Base", environment, new Vector3(0f, FloorY + 0.10f, 3.58f), new Vector3(0.85f, 0.20f, 0.75f), dark, true);

            var rimCenter = new GameObject("Rim Center").transform;
            rimCenter.SetParent(environment, false);
            rimCenter.localPosition = new Vector3(0f, rimY, RimZ);
            BuildRim(environment, rimCenter.localPosition, rimMaterial);

            var balls = new List<BasketballBall>
            {
                CreateBall("Basketball Center", environment, new Vector3(0f, FloorY + BasketballRules.BallRadius, -1.25f), orange, folder),
                CreateBall("Basketball Right A", environment, new Vector3(1.45f, FloorY + BasketballRules.BallRadius, -1.55f), orange, folder),
                CreateBall("Basketball Right B", environment, new Vector3(1.75f, FloorY + BasketballRules.BallRadius, -1.55f), orange, folder),
            };

            var demo = new GameObject("Basketball Demo").AddComponent<BasketballDemo>();
            var serialized = new SerializedObject(demo);
            serialized.FindProperty("m_RimCenter").objectReferenceValue = rimCenter;
            var array = serialized.FindProperty("m_Balls");
            array.arraySize = balls.Count;
            for (var i = 0; i < balls.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = balls[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var light = new GameObject("Court Light").AddComponent<Light>();
            light.transform.SetParent(environment, false);
            light.transform.localPosition = new Vector3(0f, FloorY + 3.4f, 0.4f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.92f, 0.78f);
            light.intensity = 2.4f;
            light.range = 9f;
            light.shadows = LightShadows.Soft;
        }

        static BasketballBall CreateBall(string name, Transform parent, Vector3 position, Material material, string folder)
        {
            var ball = StereoBuilder.CreatePrimitive(PrimitiveType.Sphere, name, parent, material, keepCollider: true);
            ball.transform.localPosition = position;
            ball.transform.localScale = Vector3.one * BasketballRules.BallRadius * 2f;
            var collider = ball.GetComponent<SphereCollider>();
            collider.material = BallPhysicsMaterial(folder);
            var body = ball.AddComponent<Rigidbody>();
            body.mass = BasketballRules.BallMass;
            body.useGravity = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearDamping = 0.015f;
            body.angularDamping = 0.05f;
            var grab = ball.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.throwOnDetach = true;
            grab.useDynamicAttach = true;
            grab.attachEaseInTime = 0.04f;
            return ball.AddComponent<BasketballBall>();
        }

        static PhysicsMaterial BallPhysicsMaterial(string folder)
        {
            var path = $"{folder}/Basketball Physics.physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material != null)
                return material;
            material = new PhysicsMaterial("Basketball Physics")
            {
                dynamicFriction = 0.55f,
                staticFriction = 0.6f,
                bounciness = 0.76f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Maximum,
            };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void BuildRim(Transform parent, Vector3 center, Material material)
        {
            const int segments = 24;
            var circumference = 2f * Mathf.PI * BasketballRules.RimRadius;
            for (var i = 0; i < segments; i++)
            {
                var degrees = i * 360f / segments;
                var radians = degrees * Mathf.Deg2Rad;
                var position = center + new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * BasketballRules.RimRadius;
                var segment = Box($"Rim {i + 1:00}", parent, position,
                    new Vector3(circumference / segments * 1.08f, 0.03f, 0.03f), material, true);
                segment.transform.localRotation = Quaternion.Euler(0f, degrees, 0f);
            }
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider)
        {
            var box = StereoBuilder.CreatePrimitive(PrimitiveType.Cube, name, parent, material, keepCollider: collider);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            return box;
        }
    }
}
