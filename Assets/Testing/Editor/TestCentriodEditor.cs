using SealTheSlice;
using UnityEditor;
using UnityEngine;
using static UnityEditor.Experimental.AssetDatabaseExperimental.AssetDatabaseCounters;

[CustomEditor(typeof(CentroidTester))]
public class TestCentriodEditor : Editor
{

    private CentroidTester tester;
    private void OnEnable()
    {
        tester = target as CentroidTester;
    }

    private void OnSceneGUI()
    {

        var vertices = tester.points.ConvertAll(p => new VertexData(-1, Vector3.Scale(p, tester.transform.lossyScale), Vector3.zero, Vector2.zero));

        Plane plane = new Plane(vertices[0].position, vertices[1].position, vertices[2].position);

        Polygon polygon = new Polygon(vertices, plane);
        Handles.matrix = Matrix4x4.TRS(tester.transform.position, tester.transform.rotation, tester.transform.lossyScale);
        Vector3 center = polygon.Centeroid;

        DrawPolygon(tester);
        HandleCenter(tester, center);
        HandlePoints(tester);
    }


    private void HandlePoints(CentroidTester tester)
    {
        Handles.color = Color.white;
        for (int i = 0; i < tester.points.Count; i++)
        {
            int nextIndex = i + 1 < tester.points.Count ? i + 1 : 0;
            Vector3 nextPoint = tester.points[nextIndex];

            Vector3 changedPoint = Handles.FreeMoveHandle(tester.points[i], 0.08f, Vector3.zero, Handles.SphereHandleCap);

            if (changedPoint != tester.points[i])
            {
                Undo.RecordObject(tester, "");
                Undo.SetCurrentGroupName($"Edit the cut shape of {tester.name}");
                tester.points[i] = changedPoint;
            }
        }
    }

    private void HandleCenter(CentroidTester tester, Vector3 center)
    {
        Handles.color = Color.blue;
        Vector3 newCenter = Handles.FreeMoveHandle(center, 0.1f, Vector3.zero, Handles.SphereHandleCap);
        Vector3 offset = newCenter - center;

        if (offset != Vector3.zero)
        {
            Undo.RecordObject(tester, "");
            Undo.SetCurrentGroupName($"Moved the cut shape of {tester.name}");

            EditorUtility.SetDirty(tester);
            for (int i = 0; i < tester.points.Count; i++)
            {
                tester.points[i] += offset;
            }
        }
    }

    private void DrawPolygon(CentroidTester tester)
    {
        Handles.color = new Color(0, 1, 0, 0.5f);

        Handles.DrawAAConvexPolygon(tester.points.ToArray());
    }

}
