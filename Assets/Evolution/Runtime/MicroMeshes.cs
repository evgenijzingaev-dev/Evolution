using System.Collections.Generic;
using UnityEngine;
namespace Evolution.Runtime
{
    internal static class MicroMeshes
    {
        // 117 vertices instead of a built-in sphere for every organelle and mote.
        public static Mesh Cell(int rings = 8, int sides = 12, bool amoeba = false, bool ciliate = false, bool rod = false)
        {
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new List<int>();
            var uv = new List<Vector2>(); var tangents = new List<Vector4>();
            for (int y = 0; y <= rings; y++) for (int x = 0; x <= sides; x++) {
                float latitude = Mathf.PI * y / rings, longitude = 2 * Mathf.PI * x / sides;
                var n = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude) * Mathf.Sin(longitude));
                vertices.Add(amoeba ? AmoebaVertex(n) : ciliate ? CiliateVertex(n) : rod ? RodVertex(n) : n * .5f); normals.Add(n); uv.Add(new Vector2(x / (float)sides, y / (float)rings));
                tangents.Add(new Vector4(-Mathf.Sin(longitude), 0, Mathf.Cos(longitude), 1));
                if (y < rings && x < sides) {
                    int a = y * (sides + 1) + x, b = a + sides + 1;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
                }
            }
            var mesh = new Mesh { name = "Micro cell (low polygon)" };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTangents(tangents); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            // Includes inherited axial growth plus the largest animated division stretch.
            if (amoeba || ciliate || rod) mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4.2f); return mesh;
        }
        static Vector3 RodVertex(Vector3 n)
        {
            const float halfLength = .67f, radius = .34f;
            float x = n.x * halfLength;
            // The central wall has constant width; each end closes in a rounded cap.
            float cap = Mathf.Clamp01((Mathf.Abs(x) - (halfLength - radius)) / radius);
            float width = radius * Mathf.Sqrt(1 - cap * cap);
            var radial = new Vector2(n.y, n.z).normalized * width;
            return new Vector3(x, radial.x, radial.y);
        }

        // Taper and bend the elongated body as in the shared ciliate morphology.
        static Vector3 CiliateVertex(Vector3 n)
        {
            float axial = n.x;
            float curve = .31f * (1 - axial * axial) * (axial + .13f);
            return .5f * new Vector3(1.55f * axial, n.y * (1 - .16f * axial),
                n.z * (1.07f - .29f * axial) + curve);
        }

        // Port the four tapered lobes from the shared morphology generator.
        static Vector3 AmoebaVertex(Vector3 n)
        {
            float polar = Mathf.Acos(Mathf.Clamp(n.x, -1, 1));
            float azimuth = Mathf.Atan2(n.z, n.y);
            float extension = Lobe(polar, azimuth, 1.02f, .35f, .40f, .22f, .58f)
                + Lobe(polar, azimuth, 1.72f, 2.10f, .35f, .24f, .45f)
                + Lobe(polar, azimuth, 1.31f, 4.20f, .46f, .38f, .68f)
                + Lobe(polar, azimuth, 2.23f, 5.35f, .30f, .24f, .38f);
            float asymmetry = .075f * Mathf.Sin(2 * azimuth + .5f + 1.1f * n.x)
                + .052f * Mathf.Cos(3 * azimuth - 1.2f * n.x);
            float stretch = extension + asymmetry;
            return .5f * new Vector3(n.x * (1 + stretch * Mathf.Sin(polar)), n.y * (1 + stretch), n.z * (1 + stretch));
        }

        static float Lobe(float polar, float azimuth, float centerPolar, float centerAzimuth,
            float widthPolar, float widthAzimuth, float amplitude)
        {
            float around = Mathf.DeltaAngle(centerAzimuth * Mathf.Rad2Deg, azimuth * Mathf.Rad2Deg)
                * Mathf.Deg2Rad * Mathf.Sin(centerPolar) / widthAzimuth;
            float along = (polar - centerPolar) / widthPolar;
            return amplitude * Mathf.Exp(-2.2f * (along * along + around * around));
        }

        public static Mesh Habitat()
        {
            var mesh = new Mesh { name = "Continuous habitat tile" };
            mesh.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        public static Mesh LightSheet()
        {
            var mesh=new Mesh { name="Soft water light volume" };
            mesh.vertices=new[] { new Vector3(-.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0),new Vector3(.5f,-.5f,0) };
            mesh.uv=new[] { new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0) };
            mesh.triangles=new[] { 0,1,2,0,2,3 }; mesh.RecalculateBounds(); return mesh;
        }
    }
}
