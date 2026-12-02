using Godot;
using System.Collections.Generic;

/// <summary>
/// Rounded box mesh with a "cross" UV atlas (4 columns x 3 rows):
///            [ Top ]
///   [Right][Front][ Left][Back]
///            [Bottom]
/// Front faces -Z (the direction a character looks). "Right" is the character's right (+X).
/// uvRect selects which part of a bigger texture this box uses (e.g. torso = left half of a shirt).
/// </summary>
public static class RoundedBox
{
    // face order: 0 Front(-Z), 1 Back(+Z), 2 Right(+X), 3 Left(-X), 4 Top(+Y), 5 Bottom(-Y)
    private static readonly Vector3[] N =
    {
        new Vector3(0, 0, -1), new Vector3(0, 0, 1), new Vector3(1, 0, 0),
        new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, -1, 0)
    };
    private static readonly Vector3[] S =
    {
        new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, -1),
        new Vector3(0, 0, 1), new Vector3(-1, 0, 0), new Vector3(-1, 0, 0)
    };
    private static readonly Vector3[] T =
    {
        new Vector3(0, 1, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 0),
        new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1)
    };
    private static readonly int[] Col = { 1, 3, 0, 2, 1, 1 };
    private static readonly int[] Row = { 1, 1, 1, 1, 0, 2 };

    public static readonly Rect2 FullUv = new Rect2(0, 0, 1, 1);

    public static ArrayMesh Build(Vector3 size, float radius, Rect2 uvRect, int seg = 8)
    {
        Vector3 h = size / 2f;
        float r = Mathf.Clamp(radius, 0.001f, Mathf.Min(h.X, Mathf.Min(h.Y, h.Z)) - 0.0005f);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var idx = new List<int>();

        void Tri(int a, int b, int c)
        {
            Vector3 cross = (verts[b] - verts[a]).Cross(verts[c] - verts[a]);
            Vector3 avg = norms[a] + norms[b] + norms[c];
            // Godot front faces are clockwise
            if (cross.Dot(avg) > 0f) { idx.Add(a); idx.Add(c); idx.Add(b); }
            else { idx.Add(a); idx.Add(b); idx.Add(c); }
        }

        for (int f = 0; f < 6; f++)
        {
            Vector3 n = N[f], s = S[f], t = T[f];
            float sizeS = Mathf.Abs(s.X) * size.X + Mathf.Abs(s.Y) * size.Y + Mathf.Abs(s.Z) * size.Z;
            float sizeT = Mathf.Abs(t.X) * size.X + Mathf.Abs(t.Y) * size.Y + Mathf.Abs(t.Z) * size.Z;
            float half = Mathf.Abs(n.X) * h.X + Mathf.Abs(n.Y) * h.Y + Mathf.Abs(n.Z) * h.Z;
            int baseIndex = verts.Count;

            for (int j = 0; j <= seg; j++)
            {
                float b = 0.5f - 0.5f * Mathf.Cos(Mathf.Pi * j / seg);   // cluster vertices near the edges
                for (int i = 0; i <= seg; i++)
                {
                    float a = 0.5f - 0.5f * Mathf.Cos(Mathf.Pi * i / seg);
                    Vector3 p = s * ((a - 0.5f) * sizeS) + t * ((b - 0.5f) * sizeT) + n * half;
                    var inner = new Vector3(
                        Mathf.Clamp(p.X, -h.X + r, h.X - r),
                        Mathf.Clamp(p.Y, -h.Y + r, h.Y - r),
                        Mathf.Clamp(p.Z, -h.Z + r, h.Z - r));
                    Vector3 nn = (p - inner).Normalized();
                    verts.Add(inner + nn * r);
                    norms.Add(nn);
                    uvs.Add(new Vector2(
                        uvRect.Position.X + uvRect.Size.X * (Col[f] + a) / 4f,
                        uvRect.Position.Y + uvRect.Size.Y * (Row[f] + (1f - b)) / 3f));
                }
            }
            for (int j = 0; j < seg; j++)
                for (int i = 0; i < seg; i++)
                {
                    int i0 = baseIndex + j * (seg + 1) + i;
                    int i1 = i0 + 1;
                    int i2 = i0 + seg + 1;
                    int i3 = i2 + 1;
                    Tri(i0, i2, i1);
                    Tri(i1, i2, i3);
                }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = norms.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
