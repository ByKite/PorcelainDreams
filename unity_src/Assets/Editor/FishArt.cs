using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

public static class FishArt
{
    const string Generated = "Assets/Generated/";
    const int Girth = 24;
    static readonly Vector2 Ivory = new Vector2(.90625f, .125f);
    static readonly Vector2 Ink = new Vector2(.96875f, .125f);

    public static FishMotion Build(Transform parent)
    {
        var paint = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/KoiInk.png");
        if (!paint) throw new InvalidOperationException("Missing Assets/Art/KoiInk.png");
        var glaze = Glaze("KoiPorcelain", Color.white, .04f, .61f);
        glaze.SetTexture("_BaseMap", paint);
        EditorUtility.SetDirty(glaze);
        var gold = Glaze("KoiGold", new Color(1f, .68f, .24f), .53f, .54f);
        var root = new GameObject("Koi").transform;
        root.SetParent(parent, false);
        var motion = root.gameObject.AddComponent<FishMotion>();

        Transform Segment(string name, Transform joint, float pivot, float start, float end, int rows, Action<Surface> detail=null)
        {
            var shape = new Surface();
            // The ends overlap like the edges of scales, so flexion never opens a hole.
            bool head = end > .49f;
            float X(float u) => Lerp(start, end, u);
            shape.Patch(rows, Girth, (u, v) => {
                float x = X(u);
                float bevel = 1f - .095f * (1f - SmoothStep(0f, 1f, (x-start)/.012f));
                if (!head) bevel -= .095f * (1f - SmoothStep(0f, 1f, (end-x)/.012f));
                return Skin(x, (2*v-1)*PI, bevel);
            }, (u, v) => new Vector2((8f+(X(u)+.25f)*1520f/.75f)/2048f, v));
            shape.Cap(start, false);
            shape.Cap(end, true);

            detail?.Invoke(shape);
            var tr = shape.Bake(name, joint, new Vector3(pivot, 0, 0), glaze, root);
            var line = new Surface();
            foreach (int side in new[] {-1, 1})
            {
                float lo = Max(start + .003f, -.205f), hi = Min(.336f, end - .003f);
                line.Tube(CeilToInt((hi-lo)*94), u => {
                    float x = Lerp(lo, hi, u);
                    float theta = 1.44f - 1.5f*x - .59f*SmoothStep(0, 1, (x-.218f)/.12f)
                        + .055f*Sin(44*x) + .031f*Sin(105*x)
                        + .014f*Sin(229*x) + .008f*Sin(370*x);
                    return Skin(x, -side*theta, 1.012f);
                }, u => .0027f + .00033f*Sin(120*Lerp(lo, hi, u)), Vector3.forward, Ivory);
                if (head)
                    line.Tube(8, u => Skin(.235f+.049f*u, -side*(1.015f+.15f*Sin(2*u)+.026f*Sin(16*u)),
                        1.011f), u => Lerp(.0019f,.00035f,u), Vector3.forward, Ivory);
            }
            line.Bake(name + "Gold", tr, new Vector3(pivot, 0, 0), gold, root);
            return tr;
        }

        motion.chest = Segment("KoiChest", root, .195f, .083f, .497f, 26, Face);
        motion.flank = Segment("KoiFlank", motion.chest, .10f, -.052f, .117f, 10, Pelvic);
        motion.waist = Segment("KoiWaist", motion.flank, -.036f, -.148f, -.020f, 9);
        motion.stalk = Segment("KoiStalk", motion.waist, -.135f, -.232f, -.122f, 8);

        var tail = new Surface();
        tail.Fin(11, 26, (u, v) => {
            float w = v*2-1;
            float lobe = Pow(Abs(w), .78f) * (1f - .21f*Pow(Abs(w), 9));
            float x = Lerp(-.195f, -.368f - .1521f*lobe + .004f*Cos(26*PI*v), u);
            float y = -.014f + w*Lerp(.022f, .136f, u) + .023f*Sin(PI*u)*w
                + .017f*Sin(2.3f*PI*u+.8f*w)*u + .01f*u*u;
            float z = u*(.014f*Sin(5*u+2*w) + .007f*Sin(8*u-3*w))
                + (.001f+.0016f*u)*Cos(v*26*PI);
            return new Vector3(x, y, z);
        });
        motion.tail = tail.Bake("KoiTail", motion.stalk, new Vector3(-.206f, -.014f, 0), glaze, root);

        var sail = new Surface();
        sail.Fin(8, 20, (u,v) => {
            float x = .218f-.193f*v;
            var lip = Skin(x, 0);
            float h = (.061f + .054f*Sin(PI*Pow(v,.62f)))*(1-.89f*v) + .003f*Cos(26*PI*v)
                - .011f*Exp(-Pow((v-.28f)/.045f,2f)) + .006f*Sin(6*PI*v);
            return lip + new Vector3(-u*(.078f+.076f*v)-.023f*u*u,
                -.011f + h*Sin(u*2.03f) - .041f*u*v,
                u*(.007f*Sin(7*v+4*u) + .0016f*Sin(26*PI*v)));
        });
        motion.dorsal = sail.Bake("KoiDorsal", motion.chest, new Vector3(.14f, .091f, 0), glaze, root);

        Transform Pectoral(int side)
        {
            var fin = new Surface();
            var basePoint = new Vector3(.27f, -.036f, side*.059f);
            fin.Fin(8, 16, (u,v) => {
                float ray = u*(.12f+.062f*Sin(PI*v) + .004f*Cos(26*PI*v));
                return basePoint + new Vector3(-ray*(1f-.36f*v) - .021f*u*u,
                    .012f-.028f*v-ray*(.15f+.65f*v) + .015f*Sin(5.8f*u),
                    side*(.011f*(v-.55f) + ray*(.68f-.28f*v) + u*.002f*Sin(26*PI*v)));
            }, .33f);
            return fin.Bake(side < 0 ? "KoiFinL" : "KoiFinR", motion.chest, basePoint, glaze, root);
        }
        motion.leftFin = Pectoral(-1);
        motion.rightFin = Pectoral(1);

        return motion;
    }

    static void Pelvic(Surface pelvic)
    {
        foreach (int side in new[] {-1, 1})
            pelvic.Fin(6, 10, (u,v) => new Vector3(
                .068f-.028f*v-u*(.086f+.043f*Sin(PI*v)),
                -.072f-u*(.052f+.012f*Sin(5*v)) + .008f*Sin(7*u),
                side*(.019f+.012f*v+u*(.048f-.026f*v)+.0017f*Sin(18*PI*v))), .32f);
    }

    static Material Glaze(string name, Color color, float metal, float gloss)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metal);
        mat.SetFloat("_Smoothness", gloss);
        AssetDatabase.CreateAsset(mat, Generated + name + ".mat");
        return mat;
    }

    // Longitudinal stations: x, centreline, dorsal radius, transverse radius.
    static readonly Vector4[] Profile = {
        new Vector4(-.232f,-.014f,.008f,.004f), new Vector4(-.20f,-.014f,.026f,.013f),
        new Vector4(-.147f,-.013f,.032f,.019f), new Vector4(-.061f,-.012f,.051f,.032f),
        new Vector4(.043f,-.005f,.077f,.055f), new Vector4(.142f,.001f,.096f,.071f),
        new Vector4(.217f,.004f,.101f,.077f), new Vector4(.286f,.006f,.097f,.074f),
        new Vector4(.351f,.010f,.084f,.067f), new Vector4(.414f,.011f,.062f,.052f),
        new Vector4(.467f,.006f,.036f,.032f), new Vector4(.491f,.004f,.015f,.020f),
        new Vector4(.497f,.004f,.001f,.001f)
    };

    static Vector3 Skin(float x, float angle, float scale=1f)
    {
        int i = 0;
        while (i < Profile.Length - 2 && x > Profile[i+1].x) ++i;
        Vector4 p = Profile[Max(i-1,0)], a = Profile[i], b = Profile[i+1], q = Profile[Min(i+2, Profile.Length-1)];
        float t = InverseLerp(a.x, b.x, x), dx = b.x-a.x;
        Vector4 r = Vector4.Lerp(a, b, t*t*(3-2*t))
            + (b-p)*(dx*t*(t-1)*(t-1)/(b.x-p.x)) + (q-a)*(dx*t*t*(t-1)/(q.x-a.x));
        return new Vector3(x, r.y + scale*r.z*Cos(angle), -scale*r.w*Sin(angle));
    }

    static void Face(Surface head)
    {
        foreach (int side in new[] {-1, 1})
        {
            Vector3 Eye(float r, float angle)
            {
                float dx = .0184f*r*Cos(angle), dy = .0184f*r*Sin(angle);
                return new Vector3(.411f+dx, .034f+dy, side*(.047f-.39f*dx-.29f*dy+.010f*(1-r*r)));
            }
            head.Patch(3, 20, (u,v) => Eye(.004f+u, side*2*PI*v),
                (u,v) => new Vector2((1664f+120f*u*Cos(2*PI*v))/2048f, (128f+120f*u*Sin(side*2*PI*v))/1024f));
            head.Tube(20, u => Eye(1f, 2*PI*u), u => .0026f, Vector3.forward, Ivory);
            head.Patch(5, 12, (u,v) => {
                float x = .352f - (.052f+.012f*Sin(v*PI))*u + .029f*Pow(2*v-1,2);
                float a = .88f + 1.67f*v;
                return Skin(x, -side*a, .982f+.106f*Sin(PI*v)*Sin(u*2.34f));
            }, (u,v) => new Vector2((1544f+496f*(.67f+.30f*u))/2048f, 1f-(8+v*752f)/1024f), side<0);
            head.Tube(12, v => {
                float x = .30f - .012f*Sin(v*PI) + .029f*Pow(2*v-1,2);
                return Skin(x, -side*(.88f+1.67f*v), .982f+.076f*Sin(PI*v));
            }, v => .0028f, Vector3.forward, Ivory);
            head.Tube(12, u => new Vector3(.478f-.061f*u*u+.012f*Sin(4*u), -.003f-.068f*u,
                side*(.024f+.043f*Sin(2*u))), u => .004f-.0036f*u, Vector3.forward, Ivory);
        }

        Vector3 Lip(float u)
        {
            float s = 2*u-1;
            return new Vector3(.495f-.024f*s*s, .003f-.009f*s*s, .029f*s);
        }
        head.Tube(12, Lip, u => .0033f, Vector3.up, Ink);
        head.Tube(12, u => Lip(u)+new Vector3(-.001f,.006f,0), u => .006f, Vector3.up, Ivory);
        head.Tube(12, u => Lip(u)+new Vector3(-.003f,-.0055f,0), u => .0047f, Vector3.up, Ivory);
    }

    sealed class Surface
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> texcoords = new List<Vector2>();
        readonly List<int> triangles = new List<int>();

        public void Cap(float x, bool nose)
        {
            int center = vertices.Count;
            vertices.Add(Skin(x, 0f, 0f));
            texcoords.Add(Ivory);
            for (int j=0; j<Girth; ++j)
            {
                vertices.Add(Skin(x, (2f*j/Girth-1)*PI, x>.49f ? 1 : .905f));
                texcoords.Add(Ivory);
                int a = center+1+j, b = center+1+(j+1)%Girth;
                triangles.Add(center);
                triangles.Add(nose ? b : a);
                triangles.Add(nose ? a : b);
            }
        }

        public void Patch(int rows, int cols, Func<float,float,Vector3> point, Func<float,float,Vector2> uv, bool reverse=false)
        {
            int first = vertices.Count;
            for (int i=0; i<=rows; ++i)
            for (int j=0; j<=cols; ++j)
            {
                float u = (float)i/rows, v = (float)j/cols;
                vertices.Add(point(u,v));
                texcoords.Add(uv(u,v));
                if (i==rows || j==cols) continue;
                int a = first + i*(cols+1)+j, b = a + cols+1, c = a+1, d = b+1;
                if (reverse) (b,c) = (c,b);
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c); triangles.Add(b); triangles.Add(d);
            }
        }

        public void Fin(int rows, int cols, Func<float,float,Vector3> point, float white=0)
        {
            Vector2 UV(float u, float v) => new Vector2((1544+496*Lerp(white,1,u))/2048, 1-(8+752*v)/1024);
            Patch(rows, cols, point, UV);
            Patch(rows, cols, point, UV, true);
        }

        public void Tube(int rows, Func<float, Vector3> path, Func<float, float> radius, Vector3 up, Vector2 uv)
        {
            Patch(rows, 5, (u,v) => {
                Vector3 axis = (path(Min(1,u+.001f))-path(Max(0,u-.001f))).normalized;
                Vector3 a = Vector3.Cross(axis, up).normalized;
                Vector3 b = Vector3.Cross(a, axis);
                return path(u)+radius(u)*(Cos(v*2*PI)*a+Sin(v*2*PI)*b);
            }, (u,v) => uv);
        }

        public Transform Bake(string name, Transform parent, Vector3 pivot, Material mat, Transform root)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = parent.InverseTransformPoint(root.TransformPoint(pivot));
            for (int i=0; i<vertices.Count; ++i)
            {
                vertices[i] -= pivot;
                if (!(vertices[i].sqrMagnitude < 2f)) throw new InvalidOperationException(name + " has invalid vertices");
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, texcoords);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, Generated + name + ".asset");
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return obj.transform;
        }
    }
}
