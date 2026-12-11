using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GridPlane : MonoBehaviour
{
    [Header("Dimensioni Griglia")]
    [Tooltip("semiasse griglia X e Z (es. 50 = da -50 a +50).")]
    public float halfSize = 50f;

    [Tooltip("Distanza tra due linee consecutive della griglia.")]
    public float cellSize = 5f;

    [Tooltip("Quota Y del piano equatoriale")]
    public float planeY = 0f;
    public bool alignToCentroid = false; //if false: remains equatorial plane

    [Header("Colori")]
    public Color gridColor = new Color(0.35f, 0.5f, 0.7f, 0.35f);
    public Color axisColor = new Color(0.6f, 0.8f, 1f, 0.75f);

    private Mesh gridMesh;
    public Vector3 PlaneNormal => transform.up;
    public Plane MathPlane => new Plane(PlaneNormal, transform.position);

    void Start()
    {
        BuildGrid();
    }
#if EXTENDED_BUILD || UNITY_EDITOR
    public void BuildGrid()
    {
        // Unity horizontal plane is XZ, vertical is Y!
        // Build reference grid in XZ plane (but it will be rotated)

        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var indices = new List<int>();

        int steps = Mathf.Max(1, Mathf.RoundToInt(halfSize / cellSize));
        float maxCoord = steps * cellSize;

        for (int i = -steps; i <= steps; i++)
        {
            float coord = i * cellSize;
            Color col = (i == 0) ? axisColor : gridColor;

            // Z axis
            AddLine(
                new Vector3(coord, planeY, -maxCoord),
                new Vector3(coord, planeY, maxCoord),
                col, vertices, colors, indices);

            // X axis
            AddLine(
                new Vector3(-maxCoord, planeY, coord),
                new Vector3(maxCoord, planeY, coord),
                col, vertices, colors, indices);
        }

        if (gridMesh == null)
        {
            gridMesh = new Mesh { name = "EquatorialGridMesh" };
            GetComponent<MeshFilter>().sharedMesh = gridMesh;
        }
        else
        {
            gridMesh.Clear();
        }

        gridMesh.SetVertices(vertices);
        gridMesh.SetColors(colors);
        gridMesh.SetIndices(indices, MeshTopology.Lines, 0);
        gridMesh.RecalculateBounds();

        SetupMaterial();
    }

    private void AddLine(
        Vector3 start, Vector3 end, Color color,
        List<Vector3> vertices, List<Color> colors, List<int> indices)
    {
        int baseIndex = vertices.Count;
        vertices.Add(start);
        vertices.Add(end);
        colors.Add(color);
        colors.Add(color);
        indices.Add(baseIndex);
        indices.Add(baseIndex + 1);
    }

    private void SetupMaterial()
    {
        var mr = GetComponent<MeshRenderer>();
        if (mr.sharedMaterial != null) return;

        // Sprites/Default for every shader type
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            mr.sharedMaterial = new Material(shader);
        }
    }

    public void UpdateOrientation(Vector3 centroid)
    {
        if (!alignToCentroid || centroid.sqrMagnitude < 0.0001f)
        {
            transform.rotation = Quaternion.identity;
            return;
        }

        Vector3 dir = centroid.normalized;

        // avoid singularities when dot || .up
        Vector3 upHint = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.999f
            ? Vector3.forward
            : Vector3.up;

        transform.rotation = Quaternion.LookRotation(dir, upHint);
    }
#else
    // not needed fallback
    public void BuildGrid()
    {
        return;
    }
#endif
}
