using System.Collections.Generic;
using UnityEngine;

namespace OutpostZero
{
    // Renders the rig into the same transparent layer used by the 2D characters.
    sealed class LongbowRig
    {
        const int Layer = 31;
        const int Resolution = 384;
        const float BodyHeight = 1.86f;
        static readonly Color Suit = new(.28f, .24f, .36f);
        static readonly Color Plate = new(.39f, .33f, .49f);
        static readonly Color Dark = new(.16f, .14f, .22f);
        static readonly Color Violet = new(.68f, .46f, .94f);
        static readonly Color Linen = new(.80f, .74f, .90f);
        static readonly Color HairShadow = new(.57f, .50f, .69f);
        static readonly Color Skin = new(1f, .81f, .76f);
        static readonly Color Strap = new(.27f, .235f, .30f);
        static readonly Color Buckle = new(.67f, .58f, .65f);
        readonly GameObject stage;
        readonly Camera camera;
        readonly Transform model, hips, torso, head, bow;
        readonly Limb[] arms = new Limb[2], legs = new Limb[2];
        readonly Transform arrow;
        readonly LineRenderer stringLine;
        readonly List<Mesh> meshes = new();
        readonly Material material, stringMaterial;
        readonly RenderTexture image;
        float stride, gait, draw, yaw;
        bool shown;

        static Vector3 V(float x, float y, float z) => new(x, y, z);

        public LongbowRig(Shader shader)
        {
            stage = new GameObject("Longbow 3D render stage") { hideFlags = HideFlags.HideAndDontSave };
            stage.transform.position = V(0, 0, 50);
            material = new Material(shader);
            material.SetTexture("_ReferenceArt", Resources.Load<Texture2D>("Gameplay/longbow"));
            stringMaterial = new Material(shader);
            image = new RenderTexture(Resolution, Resolution, 24, RenderTextureFormat.ARGB32);
            image.Create();

            camera = Node("Portrait camera", stage.transform).gameObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.localPosition = V(0, 2.19f, -4.25f);
            camera.transform.LookAt(stage.transform.TransformPoint(V(0, 1.02f, 0)));
            camera.orthographic = true;
            camera.orthographicSize = 1.23f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.targetTexture = image;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.cullingMask = 1 << Layer;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 10;

            model = Node("Root", stage.transform);
            hips = Node("Pelvis", model);
            Paint(hips,
                Oval(0, .016f, 0, .205f, .14f, .112f, Suit),
                Oval(0, .085f, -.006f, .205f, .039f, .123f, Strap),
                Oval(0, .083f, -.128f, .044f, .028f, .013f, Buckle),
                Oval(0, .083f, -.14f, .025f, .016f, .005f, Dark),
                Oval(.169f, .03f, -.078f, .061f, .075f, .05f, Strap, -12),
                Oval(-.169f, .03f, -.078f, .061f, .075f, .05f, Strap, 12),
                Oval(.174f, .055f, .081f, .062f, .067f, .051f, Strap, -12),
                Oval(-.174f, .055f, .081f, .062f, .067f, .051f, Strap, 12),
                Oval(.187f, .047f, -.125f, .013f, .014f, .006f, Buckle),
                Oval(-.187f, .047f, -.125f, .013f, .014f, .006f, Buckle));

            torso = Node("Chest", hips);
            BuildWrap(torso, "Fitted jacket", 5, Suit, new[]
            {
                new Vector4(-.051f,.160f,.101f,0),
                new Vector4(.048f,.178f,.113f,0),
                new Vector4(.104f,.153f,.102f,0),
                new Vector4(.167f,.153f,.108f,-.004f),
                new Vector4(.225f,.173f,.124f,-.008f),
                new Vector4(.282f,.191f,.120f,-.009f),
                new Vector4(.334f,.185f,.099f,0),
                new Vector4(.374f,.146f,.078f,.004f),
                new Vector4(.407f,.073f,.065f,.003f),
                new Vector4(.462f,.059f,.057f,0)
            });
            Paint(torso,
                Oval(.065f, .212f, .144f, .063f, .198f, .066f, Dark, -23),
                Oval(.136f, .38f, .136f, .071f, .032f, .069f, Strap, -23),
                Oval(.138f, .398f, .137f, .058f, .018f, .055f, Dark, -23),
                Oval(.143f, .466f, .112f, .012f, .097f, .011f, Violet, -19),
                Oval(.18f, .45f, .144f, .013f, .102f, .011f, Violet, -30),
                Oval(.166f, .474f, .167f, .011f, .11f, .011f, Violet, -25),
                Oval(.127f, .447f, .174f, .011f, .093f, .011f, Violet, -18));

            head = Node("Head", torso);
            head.localPosition = V(0, .563f, -.003f);
            BuildWrap(head, "Illustrated head", 4, HairShadow, new[]
            {
                new Vector4(-.165f,.012f,.013f,.013f),
                new Vector4(-.145f,.086f,.073f,.016f),
                new Vector4(-.111f,.122f,.117f,.016f),
                new Vector4(-.060f,.150f,.145f,.017f),
                new Vector4(-.007f,.158f,.154f,.014f),
                new Vector4(.049f,.160f,.152f,.012f),
                new Vector4(.102f,.149f,.141f,.010f),
                new Vector4(.154f,.119f,.117f,.012f),
                new Vector4(.191f,.079f,.082f,.015f),
                new Vector4(.216f,.042f,.044f,.016f),
                new Vector4(.224f,.002f,.002f,.016f)
            });

            for (int i = 0; i < 2; i++)
            {
                arms[i] = MakeArm(i);
                legs[i] = MakeLeg(i);
            }

            bow = Node("Recurve grip", arms[0].end);
            var bowParts = new List<Shape> { Oval(0,0,0,.035f,.09f,.044f,Dark) };
            foreach (float sign in new[] { -1f, 1f })
            {
                Vector3 grip = V(0, sign * .055f, 0);
                Vector3 riser = V(0, sign * .24f, -.076f);
                Vector3 limb = V(0, sign * .43f, -.051f);
                Vector3 tip = BowTip(sign);
                bowParts.Add(Beam(grip, riser, .032f, .038f, Plate));
                bowParts.Add(Beam(riser, limb, .021f, .029f, Dark));
                bowParts.Add(Beam(limb, tip, .017f, .02f, Plate));
                foreach (float side in new[] { -1f, 1f })
                {
                    bowParts.Add(Beam(V(side*.026f,grip.y,grip.z), V(side*.026f,riser.y,riser.z), .009f, .015f, Violet));
                    bowParts.Add(Beam(V(side*.017f,riser.y,riser.z), V(side*.017f,limb.y,limb.z), .006f, .012f, Buckle));
                }
            }
            Paint(bow, bowParts.ToArray());

            stringLine = Node("Tensioned string", model).gameObject.AddComponent<LineRenderer>();
            stringLine.useWorldSpace = false;
            stringLine.positionCount = 3;
            stringLine.widthMultiplier = .008f;
            stringLine.sharedMaterial = stringMaterial;
            stringLine.startColor = stringLine.endColor = new Color(.87f, .78f, .98f);

            arrow = Node("Nocked arrow", model);
            Paint(arrow,
                Beam(Vector3.zero, V(0,0,.77f), .009f, .009f, Linen),
                Oval(0,0,.78f,.022f,.018f,.049f,Violet),
                Oval(0,0,.063f,.034f,.009f,.046f,Violet));
        }

        static Vector3 BowTip(float sign) => V(0, sign * .54f, -.115f);

        readonly struct Limb
        {
            public readonly Transform upper, lower, end;
            public Limb(Transform upper, Transform lower, Transform end)
            { this.upper = upper; this.lower = lower; this.end = end; }
        }

        Limb MakeArm(int index)
        {
            var upper = Node("Upper arm " + index, model);
            var lower = Node("Forearm " + index, model);
            var hand = Node("Glove " + index, model);
            BuildWrap(model, "Continuous sleeve " + index, 6, Suit, new[]
            {
                new Vector4(-.065f,.051f,.046f,0), new Vector4(0,.081f,.074f,0),
                new Vector4(.081f,.077f,.068f,0), new Vector4(.164f,.061f,.057f,0),
                new Vector4(.23f,.052f,.049f,0), new Vector4(.29f,.053f,.049f,0),
                new Vector4(.35f,.054f,.051f,0), new Vector4(.405f,.053f,.050f,0),
                new Vector4(.484f,.042f,.042f,0), new Vector4(.548f,.039f,.038f,0),
                new Vector4(.570f,.035f,.034f,0)
            }, upper, lower, .29f);
            Paint(hand, Oval(0,0,0,.040f,.066f,.039f,Dark), Oval(0,.012f,-.030f,.029f,.033f,.01f,Plate));
            return new Limb(upper, lower, hand);
        }

        Limb MakeLeg(int index)
        {
            var upper = Node("Thigh " + index, model);
            var lower = Node("Shin " + index, model);
            var boot = Node("Boot " + index, model);
            BuildWrap(model, "Continuous trouser leg " + index, index == 0 ? 7 : 8, Suit, new[]
            {
                new Vector4(-.080f,.065f,.080f,0), new Vector4(0,.106f,.103f,0),
                new Vector4(.089f,.105f,.096f,0), new Vector4(.183f,.093f,.088f,0),
                new Vector4(.278f,.080f,.074f,0), new Vector4(.364f,.067f,.065f,0),
                new Vector4(.448f,.064f,.068f,0), new Vector4(.523f,.070f,.068f,0),
                new Vector4(.607f,.068f,.065f,0), new Vector4(.692f,.058f,.055f,0),
                new Vector4(.784f,.045f,.049f,0), new Vector4(.872f,.045f,.050f,0)
            }, upper, lower, .448f);
            Paint(boot,
                Oval(0,-.006f,-.045f,.068f,.070f,.132f,Dark),
                Oval(0,.001f,-.096f,.067f,.047f,.080f,Plate),
                Oval(0,-.046f,-.055f,.071f,.023f,.130f,Dark));
            return new Limb(upper, lower, boot);
        }

        // The bind-space UVs remain fixed as the joints flex.
        void BuildWrap(Transform parent, string name, float style, Color color, Vector4[] rings,
            Transform upper = null, Transform lower = null, float joint = 0)
        {
            const int Sides = 40;
            var vertices = new List<Vector3>();
            var surface = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var weights = new List<BoneWeight>();
            float min = rings[0].x, max = rings[^1].x;
            for (int ringIndex = 0; ringIndex < rings.Length; ringIndex++)
            {
                var ring = rings[ringIndex];
                float v = (ring.x - min) / (max - min);
                for (int side = 0; side <= Sides; side++)
                {
                    float u = (float)side / Sides;
                    float angle = u * 2 * Mathf.PI;
                    vertices.Add(V(Mathf.Cos(angle) * ring.y, ring.x, ring.w + Mathf.Sin(angle) * ring.z));
                    surface.Add(V(u, v, style));
                    colors.Add(color);
                    float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(joint - .10f, joint + .10f, ring.x));
                    weights.Add(new BoneWeight { boneIndex0 = 0, boneIndex1 = 1, weight0 = 1 - weight, weight1 = weight });
                    if (ringIndex == rings.Length - 1 || side == Sides) continue;
                    int here = ringIndex * (Sides + 1) + side, next = here + 1, above = here + Sides + 1;
                    triangles.Add(here); triangles.Add(above); triangles.Add(next);
                    triangles.Add(next); triangles.Add(above); triangles.Add(above + 1);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, surface);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int i = 0; i < rings.Length; i++)
            {
                int first = i * (Sides + 1), last = first + Sides;
                normals[first] = normals[last] = (normals[first] + normals[last]).normalized;
            }
            mesh.normals = normals;
            meshes.Add(mesh);
            Transform node = Node(name, parent);
            if (upper == null)
            {
                node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                node.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            else
            {
                lower.localPosition = V(0, joint, 0);
                mesh.bindposes = new[]
                {
                    upper.worldToLocalMatrix * node.localToWorldMatrix,
                    lower.worldToLocalMatrix * node.localToWorldMatrix
                };
                mesh.boneWeights = weights.ToArray();
                var renderer = node.gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;
                renderer.rootBone = model;
                renderer.bones = new[] { upper, lower };
                renderer.sharedMaterial = material;
                renderer.localBounds = new Bounds(V(0,.9f,0), V(2,2.15f,2));
                renderer.quality = SkinQuality.Bone2;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public void Render(Vector2 heading, bool moving, bool dashing, float drawAmount, float dt)
        {
            bool loose = drawAmount < 0;
            if (loose) draw = -drawAmount;
            else draw = Mathf.MoveTowards(draw, drawAmount, dt * (drawAmount > 0 ? 13 : 6));
            gait = Mathf.MoveTowards(gait, moving ? 1 : 0, dt * 8);
            stride = Mathf.Repeat(stride + dt * (dashing ? 3.6f : 2.15f) * gait, 1);
            float targetYaw = Mathf.Atan2(-heading.x, heading.y) * Mathf.Rad2Deg;
            yaw = !shown || loose || drawAmount > 0 ? targetYaw : Mathf.MoveTowardsAngle(yaw, targetYaw, dt * 840);
            model.localRotation = Quaternion.Euler(0, yaw, 0);

            float bob = Mathf.Cos(stride * Mathf.PI * 4) * .026f * gait;
            float breath = Mathf.Sin(Time.time * 3) * .01f;
            hips.localPosition = V(0, .901f + bob + breath - (dashing ? .10f : 0), 0);
            torso.localRotation = Quaternion.Euler(dashing ? -24 : -4 * gait,
                Mathf.Sin(stride * Mathf.PI * 2) * 10 * gait * (1 - draw) + draw * 19, 0);
            head.localRotation = Quaternion.Euler(2, -draw * 15, 0);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                float step = Mathf.Repeat(stride + i * .5f, 1);
                bool planted = step < .56f;
                float travel = planted ? step / .56f : (step - .56f) / .44f;
                float reach = (dashing ? .38f : .225f) * gait;
                float footZ = (planted ? Mathf.Lerp(-reach, reach, travel) : Mathf.Lerp(reach, -reach, travel))
                    + side * draw * .085f;
                float footY = .078f + (planted ? 0 : Mathf.Sin(travel * Mathf.PI) * .18f * gait);
                Solve(legs[i], hips.localPosition + V(side * .113f, -.015f, 0),
                    V(side * (.118f + draw * .043f), footY, footZ), V(0,0,-1), .448f, .419f);
                legs[i].end.localRotation = Quaternion.Euler(planted ? 0 : Mathf.Sin(travel * Mathf.PI * 2) * 21 * gait, side * 5, 0);

                Vector3 shoulder = InModel(torso.TransformPoint(V(side * .196f, .331f, 0)));
                Vector3 relaxed = V(side * .265f, .722f + bob, (i == 0 ? -.15f : .015f) - footZ * .47f);
                Vector3 aiming = i == 0 ? V(-.203f, 1.243f, -.497f) :
                    Vector3.Lerp(V(-.13f, 1.235f, -.425f), V(.031f,1.375f,-.131f), draw);
                if (loose && i == 1) aiming += V(.13f, .025f, .12f);
                Solve(arms[i], shoulder, Vector3.Lerp(relaxed, aiming, draw),
                    V(side * .6f, -1, .4f), .29f, .273f);
                arms[i].end.localRotation = Quaternion.identity;
            }

            bow.localRotation = Quaternion.Euler(Mathf.Lerp(18, 0, draw), 0, Mathf.Lerp(-17, 0, draw));
            Vector3 high = InModel(bow.TransformPoint(BowTip(1)));
            Vector3 low = InModel(bow.TransformPoint(BowTip(-1)));
            Vector3 nock = (high + low) / 2;
            if (!loose) nock = Vector3.Lerp(nock, arms[1].end.localPosition, draw);
            stringLine.SetPosition(0, high);
            stringLine.SetPosition(1, nock);
            stringLine.SetPosition(2, low);
            arrow.gameObject.SetActive(drawAmount > .18f);
            arrow.localPosition = nock;
            Vector3 direction = arms[0].end.localPosition - nock + V(0,0,-.12f);
            arrow.localRotation = Quaternion.LookRotation(direction);
            camera.Render();
            shown = true;
        }

        Vector3 InModel(Vector3 point) => model.InverseTransformPoint(point);

        // Solve the elbow or knee with the pole choosing its bend plane.
        static void Solve(Limb limb, Vector3 start, Vector3 end, Vector3 pole, float upper, float lower)
        {
            Vector3 axis = (end - start).normalized;
            float distance = Mathf.Clamp(Vector3.Distance(end, start), .04f, upper + lower - .002f);
            Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            float along = (upper * upper + distance * distance - lower * lower) / (2 * distance);
            Vector3 joint = start + axis * along + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            end = start + axis * distance;
            limb.upper.SetLocalPositionAndRotation(start, Quaternion.FromToRotation(Vector3.up, joint - start));
            limb.lower.SetLocalPositionAndRotation(joint, Quaternion.FromToRotation(Vector3.up, end - joint));
            limb.end.localPosition = end;
        }

        public bool Draw(Vector2 feet, float height)
        {
            if (!shown || !image.IsCreated()) return false;
            Vector3 pivot = camera.WorldToViewportPoint(model.position);
            float size = height * (camera.orthographicSize * 2 / BodyHeight);
            GUI.DrawTexture(new Rect(feet.x - size * pivot.x, feet.y - size * (1 - pivot.y), size, size), image);
            return true;
        }

        public void Dispose()
        {
            Object.Destroy(stage);
            Object.Destroy(material);
            Object.Destroy(stringMaterial);
            foreach (var mesh in meshes) Object.Destroy(mesh);
            image.Release();
            Object.Destroy(image);
        }

        static Transform Node(string name, Transform parent)
        {
            var node = new GameObject(name) { layer = Layer };
            node.transform.SetParent(parent, false);
            return node.transform;
        }

        readonly struct Shape
        {
            public readonly Vector3 center, radii;
            public readonly Quaternion orientation;
            public readonly Color color;
            public Shape(Vector3 center, Vector3 radii, Quaternion orientation, Color color)
            { this.center = center; this.radii = radii; this.orientation = orientation; this.color = color; }
        }

        static Shape Oval(float x,float y,float z,float rx,float ry,float rz,Color color,float angle = 0)
            => new(V(x,y,z), V(rx,ry,rz), Quaternion.Euler(0,0,angle), color);

        static Shape Beam(Vector3 a, Vector3 b, float width, float depth, Color color)
            => new((a+b)/2,V(width,Vector3.Distance(a,b)/2 + .018f,depth),
                Quaternion.FromToRotation(Vector3.up,b-a),color);

        // Bake the painted panels for each joint into one low-poly mesh.
        void Paint(Transform bone, params Shape[] shapes)
        {
            const int Rings = 10, Sides = 16;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var surface = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var shape in shapes)
            {
                float paintType = shape.color == Linen || shape.color == HairShadow ? 1 :
                    shape.color == Suit || shape.color == Plate ? 2 :
                    shape.color == Strap || shape.color == Buckle ? 3 : 0;
                int start = vertices.Count;
                for (int ring = 0; ring <= Rings; ring++)
                {
                    float lat = ring * Mathf.PI / Rings;
                    for (int side = 0; side <= Sides; side++)
                    {
                        float lon = side * 2 * Mathf.PI / Sides;
                        Vector3 sphere = V(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                        vertices.Add(shape.center + shape.orientation * Vector3.Scale(sphere, shape.radii));
                        normals.Add(shape.orientation * V(sphere.x / shape.radii.x, sphere.y / shape.radii.y,
                            sphere.z / shape.radii.z).normalized);
                        colors.Add(shape.color);
                        surface.Add(V((float)side / Sides, (float)ring / Rings, paintType));
                        if (ring == Rings || side == Sides) continue;
                        int here = start + ring * (Sides + 1) + side;
                        int next = here + Sides + 1;
                        triangles.Add(here); triangles.Add(here + 1); triangles.Add(next);
                        triangles.Add(here + 1); triangles.Add(next + 1); triangles.Add(next);
                    }
                }
            }
            var mesh = new Mesh { name = bone.name + " painted mesh" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, surface);
            mesh.SetTriangles(triangles, 0);
            meshes.Add(mesh);
            bone.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = bone.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
