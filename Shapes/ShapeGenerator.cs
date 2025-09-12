using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MLNLab.Tasks
{
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ShapeGenerator : MonoBehaviour
    {
        [Header("Profile (inner)")]
        [SerializeField] private ProfileShape shape;

        public ProfileShape Shape { get { return shape; } }

        private PelvisControlGameManager pelvisControl = null;

        [Header("Shell")]
        [Min(0f)] public float thickness = 0.1f;
        [Min(0.01f)] public float depth = 1f;
        [Range(3, 256)] public int segments = 64;

        private const float EPS = 1e-8f; // small constant to prevent 0 qMax giving error.
        private float qMax => shape == null ? EPS : shape.qMaxVisual + EPS;

        [Header("Rendering")]
        public Material material;

        [Header("Events")]
        public UnityEvent OnGenerate;

        private MeshRenderer mr;
        private MeshFilter mf;

        // For debugging
        [Header("Debug")]
        [SerializeField] private bool showNormals = false;
        [SerializeField][Range(0.01f, 0.5f)] private float normalLength = 0.1f;

        [ContextMenu("Generate")]
        public void Generate()
        {
            BuildMesh();
            OnGenerate?.Invoke();
        }

        private void Awake()
        {
            pelvisControl ??= FindFirstObjectByType<PelvisControlGameManager>();

            if (pelvisControl)
            {
                pelvisControl.OnGameStart.AddListener(Generate);
            }
        }

        void OnValidate() => BuildMesh();

        private void BuildMesh()
        {
            if (shape == null) return;

            // sanitize
            segments = Mathf.Max(3, segments);
            thickness = Mathf.Max(0f, thickness);
            depth = Mathf.Max(0.001f, depth);

            mf = GetComponent<MeshFilter>();
            mr = GetComponent<MeshRenderer>();
            if (material) mr.sharedMaterial = material;

            int rings = segments + 1;
            int stride = 4;                // outerF, outerB, innerF, innerB
            float halfD = depth * 0.5f;
            float dq = 2f * qMax / segments;

            var verts = new List<Vector3>(rings * stride + 8);
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>(segments * stride * 6 + 2 * 6);

            // 1) Build each ring by stepping q from -maxQ -> +maxQ
            for (int i = 0; i < rings; i++)
            {
                float uFrac = (float)i / (rings - 1);

                // arc‐length coordinate
                float q = -qMax + dq * i;

                // world‐space point on profile
                Vector2 xy = shape.GetXY(q);
                float x = xy.x;
                float y = xy.y;

                // slope and outward normal in 2D
                float m = shape.GetSlope(q);
                Vector2 n2 = new Vector2(-m, 1f).normalized;
                Vector3 noff = -new Vector3(n2.x, n2.y, 0f) * thickness;

                // inner front/back (no offset)
                Vector3 iF = new Vector3(x, y, -halfD);
                Vector3 iB = new Vector3(x, y, +halfD);

                // outer front/back (plus normal offset)
                Vector3 oF = iF + noff;
                Vector3 oB = iB + noff;

                // --- UVs: simple full‐span V mapping here ---
                verts.Add(oF); uvs.Add(new Vector2(uFrac, 1f));
                verts.Add(oB); uvs.Add(new Vector2(uFrac, 0f));
                verts.Add(iF); uvs.Add(new Vector2(uFrac, 1f));
                verts.Add(iB); uvs.Add(new Vector2(uFrac, 0f));
            }

            // helper to add a quad
            void Quad(int a, int b, int c, int d)
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }

            // 2) stitch sides & caps
            for (int s = 0; s < segments; s++)
            {
                int k = s * stride;
                int kN = k + stride;

                // outer wall
                Quad(k + 0, kN + 0, kN + 1, k + 1);
                // inner wall (flip winding)
                Quad(k + 3, kN + 3, kN + 2, k + 2);
                // front cap
                Quad(k + 2, kN + 2, kN + 0, k + 0);
                // back cap
                Quad(k + 1, kN + 1, kN + 3, k + 3);
            }

            // 3) endcaps at q=±maxQ
            if (segments * dq < 2f * qMax + EPS)
            {
                // left
                int start = verts.Count;
                verts.AddRange(new[] { verts[0], verts[1], verts[3], verts[2] });
                uvs.AddRange(new[]{
            new Vector2(0,1), new Vector2(0,0),
            new Vector2(1,0), new Vector2(1,1)
        });
                Quad(start, start + 1, start + 2, start + 3);

                // right
                int baseIdx = segments * stride;
                int s2 = verts.Count;
                verts.AddRange(new[] { verts[baseIdx], verts[baseIdx + 1], verts[baseIdx + 3], verts[baseIdx + 2] });
                uvs.AddRange(new[]{
            new Vector2(0,1), new Vector2(0,0),
            new Vector2(1,0), new Vector2(1,1)
        });
                // flip winding to face +X
                tris.AddRange(new[] { s2 + 3, s2 + 2, s2 + 1, s2 + 3, s2 + 1, s2 + 0 });
            }

            // 4) upload
            var mesh = mf.sharedMesh ?? new Mesh { name = "ShapeShell" };
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
        }

        public void Show() => mr.enabled = true;
        public void Hide() => mr.enabled = false;


        void OnDrawGizmosSelected()
        {
            if (!showNormals || shape == null || !mf || !mf.sharedMesh) return;

            Mesh mesh = mf.sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;

            Gizmos.color = Color.blue;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 worldPos = transform.TransformPoint(vertices[i]);
                Vector3 worldNormal = transform.TransformDirection(normals[i]);
                Gizmos.DrawLine(worldPos, worldPos + worldNormal * normalLength);
            }
        }
    }
}
