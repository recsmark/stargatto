using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class EquatorialGridPlane : MonoBehaviour
{
    [Header("Dimensioni Griglia")]
    [Tooltip("Metà estensione della griglia su X e Z (es. 50 = da -50 a +50).")]
    public float halfSize = 50f;

    [Tooltip("Distanza tra due linee consecutive della griglia.")]
    public float cellSize = 5f;

    [Tooltip("Quota Y del piano equatoriale (di solito 0).")]
    public float planeY = 0f;

    [Header("Colori")]
    public Color gridColor = new Color(0.35f, 0.5f, 0.7f, 0.35f);
    public Color axisColor = new Color(0.6f, 0.8f, 1f, 0.75f);

    private Mesh gridMesh;

    void Start()
    {
        BuildGrid();
    }
#if EXTENDED_BUILD || UNITY_EDITOR
    public void BuildGrid()
    {
        // Unity horizontal plane is XZ, vertical is Y!
        // Build reference grid in XZ plane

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
#else
    // not needed fallback
    public void BuildGrid()
    {
        return;
    }
#endif
}