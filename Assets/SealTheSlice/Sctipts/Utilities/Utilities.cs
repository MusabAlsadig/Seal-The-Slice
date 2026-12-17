using SealTheSlice.Extentions;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace SealTheSlice
{
    public static class Utilities
    {
        public static PolygonDirection GetPolygonDirection(List<Vector2> vectors)
        {
            float area = CalculateArea(vectors);

            if (area < 0)
                return PolygonDirection.Clockwise;
            else if (area > 0)
                return PolygonDirection.CounterClockwise;
            else
                return PolygonDirection.Coliner;
        }

        public static PolygonDirection GetPolygonDirection(List<Point> Points)
        {
            float area = CalculateArea(Points);

            if (area < 0)
                return PolygonDirection.Clockwise;
            else if (area > 0)
                return PolygonDirection.CounterClockwise;
            else
                return PolygonDirection.Coliner;
        }

        

        public static Vector2 GetCenter(List<Vector2> vectors)
        {
            Vector2 center = Vector2.zero;

            vectors.ForEach(v => center += v);

            center /= vectors.Count;
            return center;
        }

        public static Vector2 GetCentroid(List<Vector2> vectors)
        {
            float x = 0;
            float y = 0;
            float area = 0;

            int count = vectors.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 current = vectors[i];
                Vector2 next = vectors[(i + 1) % count];

                float areaWeight = (current.x * next.y - next.x * current.y);

                x += (current.x + next.x) * areaWeight;
                y += (current.y + next.y) * areaWeight;

                area += areaWeight;
            }

            area /= 2;

            x /= (6 * area);
            y /= (6 * area);

            return new Vector2(x, y);
        }

        public static Vector3 GetCentroid(List<Point> points, Vector3 normal)
        {
            Organize(ref points, normal, GetMidPoint(points));

            Vector3 originToCastTo = points[0].Position;
            Vector3 axis1 = (points[1].Position - originToCastTo).normalized;
            Vector3 axis2 = Vector3.Cross(normal, axis1);

            List<Vector2> castedVectors = new List<Vector2>();
            foreach (var point in points)
            {
                float x = (point.Position.x - originToCastTo.x) * axis1.x +
                          (point.Position.y - originToCastTo.y) * axis1.y +
                          (point.Position.z - originToCastTo.z) * axis1.z;

                float y = (point.Position.x - originToCastTo.x) * axis2.x +
                          (point.Position.y - originToCastTo.y) * axis2.y +
                          (point.Position.z - originToCastTo.z) * axis2.z;

                castedVectors.Add(new Vector2(x, y));
            }

            Vector2 castedCentroid;
            if (castedVectors.Count > 3)
            {
                // polygons with 4+ vertecies need a special way to calculate centroid
                castedCentroid = Utilities.GetCentroid(castedVectors);
            }
            else
            {
                castedCentroid = GetCenter(castedVectors);
            }


            float centroidX = originToCastTo.x + axis1.x * castedCentroid.x + axis2.x * castedCentroid.y;
            float centroidY = originToCastTo.y + axis1.y * castedCentroid.x + axis2.y * castedCentroid.y;
            float centroidZ = originToCastTo.z + axis1.z * castedCentroid.x + axis2.z * castedCentroid.y;

            return new Vector3(centroidX, centroidY, centroidZ);
        }
        

        public static Vector2 Rotate(Vector2 vectorToRotate, Vector2 centerPoint, float angleInDegrees, PolygonDirection direction)
        {
            if (direction == PolygonDirection.Clockwise)
                angleInDegrees *= -1;

            float angleInRadians = angleInDegrees * (Mathf.PI / 180);
            float cosTheta = Mathf.Cos(angleInRadians);
            float sinTheta = Mathf.Sin(angleInRadians);
            return new Vector2
            {
                x =
                    cosTheta * (vectorToRotate.x - centerPoint.x) -
                    sinTheta * (vectorToRotate.y - centerPoint.y) + centerPoint.x,
                y =
                    sinTheta * (vectorToRotate.x - centerPoint.x) +
                    cosTheta * (vectorToRotate.y - centerPoint.y) + centerPoint.y
            };
        }

        public static bool TryRaycastVertexIntoPlane(Plane plane, ref VertexData vertex, Vector3 direction)
        {
            Ray ray = new Ray(vertex.position, direction);
            if (!plane.Raycast(ray, out float distance))
            {
                return false;
            }

            vertex.position += (direction * distance);
            vertex.normal = plane.normal;
            // TODO Fix Vertex uv
            //EditUV(vertex);
            return true;
        }

        public static Polygon CreatePolygon(List<Triangle> triangles, out List<Edge> edgesBetweenFaces)
        {
            // get all none repeated edges
            List<Edge> edges = new List<Edge>();
            List<Edge> multiNormalEdges = new List<Edge>();
            foreach (var triangle in triangles)
            {

                for (int i = 0; i < 3; i++)
                {
                    Edge edge = new Edge(triangle[i], triangle[(i + 1) % 3]);

                    if (edges.Contains(edge))
                    {
                        Edge oldEdge = edges[edges.IndexOf(edge)];
                        edges.Remove(edge);

                        if (oldEdge.Normal != edge.Normal)
                        {
                            multiNormalEdges.Add(edge);
                            multiNormalEdges.Add(oldEdge);
                        }
                    }
                    else
                        edges.Add(edge);
                }
            }
            edgesBetweenFaces = multiNormalEdges;

            Edge currentEdge = edges.Find(e => !multiNormalEdges.Contains(e));

            VertexData startVertex = currentEdge.a;
            VertexData currentVertex = startVertex;
            List<VertexData> vertices = new List<VertexData>();
            for (int saftyCounter = 0; saftyCounter <= 1000; saftyCounter++)
            {
                vertices.Add(currentVertex);
                currentEdge = edges.Find(e => e.Contain(currentVertex));
                edges.Remove(currentEdge);

                if (currentEdge.Normal != currentVertex.normal)
                {
                    // add 2nd vertex on the same position with different normal
                    vertices.Add(currentEdge.a);
                }

                currentVertex = currentEdge.b;

                if (currentVertex.position == startVertex.position)
                    break;

                if (saftyCounter == 1000)
                {
                    Debug.Log("too much trys");
                }
            }

            return new Polygon(vertices);
        }

        
        public static bool TryFindIntersectionPoint(Point p11, Point p12, Point p21, Point p22, out Vector3 intersection, bool ignoreIntersectionsAtPoints = false)
        {
            return TryFindIntersectionPoint(p11.Position, p12.Position, p21.Position, p22.Position, out intersection, ignoreIntersectionsAtPoints);
        }
        public static bool TryFindIntersectionPoint(VertexData p11, VertexData p12, VertexData p21, VertexData p22, out Vector3 intersection, bool ignoreIntersectionsAtPoints = false)
        {
            return TryFindIntersectionPoint(p11.position, p12.position, p21.position, p22.position, out intersection, ignoreIntersectionsAtPoints);
        }

        public static bool TryFindIntersectionPoint(Vector3 p11, Vector3 p12, Vector3 p21, Vector3 p22, out Vector3 intersection, bool ignoreIntersectionsAtPoints = false)
        {
            intersection = Vector3.zero;


            Vector3 p = p11;
            Vector3 r = p12 - p11;

            Vector3 q = p21;
            Vector3 s = p22 - p21;

            float cross_rs = Cross(r, s);

            float t = Cross(q - p, s) / cross_rs;
            float u = Cross(q - p, r) / cross_rs;

            // t == 0 means intersection is at p12
            // t == 1 means intersection is at p12
            // u == 0 means intersection is at p21
            // u == 1 means intersection is at p22
            bool isWithinLine_T;
            bool isWithinLine_U;
            if (ignoreIntersectionsAtPoints) 
            {
                isWithinLine_T = t > 0 && t < 1;
                isWithinLine_U = u > 0 && u < 1;
            }
            else
            {
                isWithinLine_T = t >= 0 && t <= 1;
                isWithinLine_U = u >= 0 && u <= 1;
            }

            if (cross_rs != 0 && isWithinLine_T && isWithinLine_U)

            {
                intersection = p + t * r;
                return true;
            }
            else
                return false;

            float Cross(Vector2 v, Vector2 w)
            {
                return v.x * w.y - v.y * w.x;
            }
        }

        public static void Organize(ref List<VertexData> vertices, Vector3 normal)
        {
            Vector3 centerPoint = Vector3.zero;

            foreach (var vertex in vertices)
            {
                centerPoint += vertex.position;
            }
            centerPoint /= vertices.Count;

            // take direction from (the first point to the center) to as starting angle for organizing
            Vector3 sideDirection = vertices[0].position - centerPoint;

            vertices = vertices.OrderBy(v => Vector3.SignedAngle(sideDirection, v.position - centerPoint, normal)).ToList();
        }

        public static void Organize(ref List<Point> points, Vector3 normal, Vector3 centroid)
        {
            Vector3 sideDirection = points[0].Position - centroid;

            points = points.OrderBy(p => Vector3.SignedAngle(sideDirection, p.Position - centroid, normal)).ToList();

            foreach (var point in points)
            {
                float angle = Vector3.SignedAngle(sideDirection, point.Position - centroid, normal);

            }
        }

        public static void OrganizeAndRemoveDuplicates(ref List<VertexData> vertices, Vector3 normal)
        {
            Organize(ref vertices, normal);

            // remove duplicates
            // since they are organized, duplicates will be next to each other
            for (int i = 0; i < vertices.Count; i++)
            {
                int nextIndex = (i + 1) % vertices.Count;
                if (vertices[i].position == vertices[nextIndex].position)
                {
                    vertices.RemoveAt(i + 1);
                    i--;
                }
            }
        }

        private static Vector3 GetMidPoint(List<Point> points)
        {

            Vector3 center = Vector3.zero;

            points.ForEach(p => center += p.Position);

            center /= points.Count;
            return center;
        }

        private static Vector3 GetMidPoint(List<Vector3> vectors)
        {
            Vector3 center = Vector3.zero;

            vectors.ForEach(v => center += v);

            center /= vectors.Count;
            return center;
        }

        private static float CalculateArea(List<Vector2> vectors)
        {
            float area = 0;
            for (int i = 0; i < vectors.Count; i++)
            {
                int nextIndex = i + 1 < vectors.Count ? i + 1 : 0;
                Vector2 point = vectors[i];
                Vector2 nextPoint = vectors[nextIndex];
                area += point.x * nextPoint.y - nextPoint.x * point.y;
            }

            area /= 2;

            return area;
        }

        private static float CalculateArea(List<Point> Points)
        {
            float area = 0;
            for (int i = 0; i < Points.Count; i++)
            {
                int nextIndex = i + 1 < Points.Count ? i + 1 : 0;
                Vector3 point = Points[i].Position;
                Vector3 nextPoint = Points[nextIndex].Position;
                area += point.x * nextPoint.y - nextPoint.x * point.y;
            }

            area /= 2;

            return area;
        }

    }
}