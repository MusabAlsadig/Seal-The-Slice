using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SealTheSlice
{
    public class PolygonMerger
    {
        /// <summary>
        /// make sure to put copys of polygons in, not originals, because this method will modify the polygons
        /// </summary>
        public static bool TryMergePolygons(Polygon basePolygon, Polygon cutPolygon, out List<PolyTree> result)
        {
            result = new List<PolyTree>();

            Polygon basePolygonCopy = basePolygon.Copy();
            Polygon cutPolygonCopy = cutPolygon.Copy();

            bool haveAtLeastOneIntersection = false;
            Dictionary<Vector3, IntersectionPoint> intersectionPoints = new Dictionary<Vector3, IntersectionPoint>();

            // find intersection points
            for (int i = 0; i < basePolygon.PointsCount; i++)
            {
                Point basePoint = basePolygon[i];

                for (int j = 0; j < cutPolygon.PointsCount; j++)
                {
                    Point cutPoint = cutPolygon[j];

                    bool intersectionFound = Utilities.TryFindIntersectionPoint(basePoint, basePoint.nextPoint, cutPoint, cutPoint.nextPoint, out Vector3 intersection);

                    if (intersectionFound)
                    {
                        haveAtLeastOneIntersection = true;
                        Vector3 normal = basePoint.vertex.normal; // all points share the same normal, so we can use any point's normal
                        Vector2 uv = CalculateUV(basePoint.vertex, basePoint.nextPoint.vertex, intersection);

                        VertexData baseIntersectionVertex = new VertexData(-1, intersection, normal, uv);
                        Point baseIntersectionPoint = new Point(baseIntersectionVertex)
                        {
                            lastPoint = basePoint,
                            nextPoint = basePoint.nextPoint
                        };
                        
                        basePoint.nextPoint.lastPoint = baseIntersectionPoint;
                        basePoint.nextPoint = baseIntersectionPoint;

                        VertexData cutIntersectionVertex = new VertexData(-1, intersection, normal, uv);

                        // this is needed, since when (i) increases, (j) will reset back to 0,
                        // and will check thoes intersections as if they are from the base cut
                        Point cutIntersectionPoint = new Point(cutIntersectionVertex)
                        {
                            lastPoint = cutPoint,
                            nextPoint = cutPoint.nextPoint
                        };

                        cutPoint.nextPoint.lastPoint = cutIntersectionPoint;
                        cutPoint.nextPoint = cutIntersectionPoint;


                        basePolygon.Insert(i + 1, baseIntersectionPoint);
                        cutPolygon.Insert(j + 1, cutIntersectionPoint);

                        try
                        {

                            intersectionPoints.Add(intersection, new IntersectionPoint(baseIntersectionPoint, cutIntersectionPoint, intersection));
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogError(e);
                        }

                    }
                }
            }

            basePolygon.Refresh();
            cutPolygon.Refresh();

            // TODO: cast cut points to the base polygon plane before adding them
            // since they have wrong (z) value
            if (haveAtLeastOneIntersection)
            {
                // trace point starting from base polygon and switching to cut polygon when intersection is found, and vice versa,
                // repeat until we reach the starting point again, then we have a new polygon
                // repeat until all points in base polygon are visited, then we have all new polygons

                List<Point> mergedPoints = new List<Point>();

                Polygon currentPolygon = basePolygon;

                Point startPoint = basePolygon.FirstOrDefault(p => !intersectionPoints.ContainsKey(p.Position));
                Point currentPoint = startPoint;

                float counter = 0; // counter to prevent infinite loop
                while (basePolygon.PointsCount > 0 && counter < 10000) 
                {
                    mergedPoints.Add(currentPoint);
                    currentPolygon.Remove(currentPoint);


                    if (intersectionPoints.TryGetValue(currentPoint.Position, out IntersectionPoint intersectionPoint))
                    {
                        // switch to the other polygon
                        if (currentPolygon == basePolygon)
                        {
                            currentPolygon = cutPolygon;
                            currentPoint = intersectionPoint.cutPoint;

                            cutPolygon.Remove(intersectionPoint.cutPoint);
                        }
                        else
                        {
                            currentPolygon = basePolygon;
                            currentPoint = intersectionPoint.basePoint;

                            basePolygon.Remove(intersectionPoint.basePoint);
                        }

                    }

                    currentPoint = currentPoint.nextPoint;
                    counter++;

                    // we reached starting point, so we have a new polygon
                    // save it and pick a new starting point from the base polygon
                    if (currentPoint == startPoint)
                    {
                        PolyTree polytree = new PolyTree
                        {
                            shape = new Polygon(mergedPoints)
                        };

                        result.Add(polytree);
                        mergedPoints = new List<Point>();

                        startPoint = basePolygon.FirstOrDefault(p => !intersectionPoints.ContainsKey(p.Position));

                        currentPolygon = basePolygon;
                        currentPoint = startPoint;
                    }
                }

                return true;
            }

            else if (IsPolygonInsideTheOther(basePolygonCopy, cutPolygonCopy))
            {
                // cut polygon totally cover base polygon, so nothing will be left
                return false;
            }
            else if (IsPolygonInsideTheOther(cutPolygonCopy, basePolygonCopy))
            {
                PolyTree polytree = new PolyTree
                {
                    shape = basePolygonCopy,
                };

                CastPolygon(basePolygonCopy, cutPolygonCopy);
                polytree.AddChild(cutPolygonCopy);

                result.Add(polytree);
                return true;
            }

            else
            {
                Debug.Log("Polygons do not intersect and are not inside each other, so they cannot be merged");
                PolyTree polytree = new PolyTree
                {
                    shape = basePolygonCopy
                };

                result.Add(polytree);
                return true;
            }

        }

        private static bool IsPolygonInsideTheOther(Polygon innerPolygon, Polygon outer)
        {
            foreach (Point basePoint in innerPolygon.points)
            {
                if (!outer.IsWithinBounds(basePoint.Position))
                {
                    return false;
                }
            }
            return true;
        }

        private static Vector2 CalculateUV(VertexData a, VertexData b, Vector3 intersection)
        {
            Vector2 uva = a.uv;
            Vector2 uvb = b.uv;

            float distance = Vector3.Distance(a.position, b.position);
            float distanceToIntersection = Vector3.Distance(a.position, intersection);

            return Vector2.Lerp(uva, uvb, distanceToIntersection / distance);
        }

        private static void CastPolygon(Polygon basePolygon, Polygon polygonToCast)
        {
            Plane basePlane = new Plane(basePolygon.points[0].vertex.normal, basePolygon[0].Position);
            foreach (var point in polygonToCast)
            {
                Utilities.TryRaycastVertexIntoPlane(basePlane, ref point.vertex, Vector3.forward);
                Utilities.TryRaycastVertexIntoPlane(basePlane, ref point.vertex, Vector3.back);
            }
        }

        private class IntersectionPoint
        {
            public Point basePoint;
            public Point cutPoint;
            public Vector3 position;
            public IntersectionPoint(Point basePoint, Point cutPoint, Vector3 position)
            {
                this.basePoint = basePoint;
                this.cutPoint = cutPoint;
                this.position = position;
            }
        }

    }
}
