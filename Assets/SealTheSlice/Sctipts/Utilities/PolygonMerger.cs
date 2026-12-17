using Sirenix.Utilities;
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
        public static bool TryMergePolygons(Polygon basePolygon, Polygon cutPolygon, out List<PolyTree> result, CutShape cutShape)
        {
            result = new List<PolyTree>();

            if (IsPolygonOutOfCutBounds(basePolygon, cutPolygon))
            {
                // cut can't possibly intersect the polygon, and not part of it
                // return the polygon normally

                PolyTree polytree = new PolyTree
                {
                    shape = basePolygon
                };

                result.Add(polytree);
                return true;
            }

            CastPolygon(basePolygon, cutPolygon);


            //foreach (Point cutPoint in cutPolygon)
            //{
            //    cutPoint.vertex.normal = basePolygon.Normal;
            //}

            Polygon basePolygonCopy = basePolygon.Copy();
            Polygon cutPolygonCopy = cutPolygon.Copy();

            bool haveAtLeastOneIntersection = false;
            Dictionary<Vector3, IntersectionPoint> intersectionPoints = new Dictionary<Vector3, IntersectionPoint>();

            SortedDictionary<int, List<Point>> basePointsToAdd = new SortedDictionary<int, List<Point>>();
            SortedDictionary<int, List<Point>> cutPointsToAdd = new SortedDictionary<int, List<Point>>();

            List<Point> cutIntersectionPoints = new List<Point>();

            // find intersection points
            for (int i = 0; i < basePolygon.PointsCount; i++)
            {
                Point basePoint = basePolygon[i];

                for (int j = 0; j < cutPolygon.PointsCount; j++)
                {
                    Point cutPoint = cutPolygon[j];

                    bool intersectionFound = Utilities.TryFindIntersectionPoint(basePoint, basePoint.nextPoint, cutPoint, cutPoint.nextPoint, out Vector3 intersection, true);

                    if (intersectionFound)
                    {
                        haveAtLeastOneIntersection = true;
                        Vector3 normal = basePoint.vertex.normal; // all points share the same normal, so we can use any point's normal
                        Vector2 uv = CalculateUV(basePoint.vertex, basePoint.nextPoint.vertex, intersection);

                        // asigne points before and after intersection to all points,
                        // later they will link to each other properly
                        VertexData baseIntersectionVertex = new VertexData(-1, intersection, normal, uv);
                        Point baseIntersectionPoint = new Point(baseIntersectionVertex)
                        {
                            previousPoint = basePoint,
                            nextPoint = basePoint.nextPoint
                        };

                        VertexData cutIntersectionVertex = new VertexData(-1, intersection, normal, uv);
                        Point cutIntersectionPoint = new Point(cutIntersectionVertex)
                        {
                            previousPoint = cutPoint,
                            nextPoint = cutPoint.nextPoint
                        };

                        try
                        {
                            intersectionPoints.Add(intersection, new IntersectionPoint(baseIntersectionPoint, cutIntersectionPoint, intersection));

                            //basePolygon.Insert(i + 1, baseIntersectionPoint);
                            //cutPolygon.Insert(j + 1, cutIntersectionPoint);

                            if (basePointsToAdd.TryGetValue(i + 1, out List<Point> basePointsAtIndex))
                            {
                                basePointsAtIndex.Add(baseIntersectionPoint);
                            }
                            else
                                basePointsToAdd.Add(i + 1, new List<Point>() { baseIntersectionPoint });

                            if (cutPointsToAdd.TryGetValue(j + 1, out List<Point> cutPointsAtIndex))
                            {
                                cutPointsAtIndex.Add(cutIntersectionPoint);
                            }
                            else
                                cutPointsToAdd.Add(j + 1, new List<Point>() { cutIntersectionPoint });

                            cutIntersectionPoints.Add(cutIntersectionPoint);

                        }
                        catch (System.Exception e)
                        {
                            Debug.LogError(e);
                        }

                    }
                }
            }


            

            // TODO: cast cut points to the base polygon plane before adding them
            // since they have wrong (z) value and wrong (uv)

            if (haveAtLeastOneIntersection)
            {
                Vector3 normalForCut = -basePolygon.Normal;
                Vector3 cutIntersectionsCentroid;

                // add intersection points
                InsertPoints(ref basePolygon, basePointsToAdd, basePolygon.Normal, basePolygon.Centeroid);

                // TODO: Remove base points which are totally inside the cut
                // currently it's lazy code that need to be improved for more unique cuts
                for (int i = 0; i < basePolygon.PointsCount; i++)
                {
                    Point basePoint = basePolygon.points[i];
                    if (cutShape.IsInside(basePoint.Position))
                    {
                        Point nextBasePoint = basePoint.nextPoint;
                        Point previousBasePoint = basePoint.previousPoint;

                        previousBasePoint.nextPoint = nextBasePoint;
                        nextBasePoint.previousPoint = previousBasePoint;

                        basePolygon.Remove(basePoint);
                        i--;
                    }
                }



                cutIntersectionsCentroid = Utilities.GetCentroid(cutIntersectionPoints, normalForCut);
                if (cutIntersectionPoints.Count <= 2)
                {
                    // for when 2 intersections points have same (x,y) values but different z (this happen on left/right/up/down sides)
                    // to order them properly, point of refrence must be on the other side from polygon centroid
                    cutIntersectionsCentroid += cutIntersectionsCentroid - Utilities.GetCentroid(basePolygon.points, basePolygon.Normal);
                }
                InsertPoints(ref cutPolygon, cutPointsToAdd, normalForCut, cutIntersectionsCentroid);


                // trace points starting from base polygon and switching to cut polygon when intersection is found, and vice versa,
                // repeat until we reach the starting point again, then we have a new polygon
                // repeat until all points in base polygon are visited, then we have all new polygons

                List<Point> mergedPoints = new List<Point>();

                Polygon currentPolygon = basePolygon;

                Point startPoint = GetStartingPoint(intersectionPoints, basePolygon);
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

                        startPoint = GetStartingPoint(intersectionPoints, basePolygon);

                        currentPolygon = basePolygon;
                        currentPoint = startPoint;
                    }
                }

                return true;
            }

            else if (IsInsideTheCut(cutShape, basePolygonCopy))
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

                //CastPolygon(basePolygonCopy, cutPolygonCopy);
                polytree.AddChild(cutPolygonCopy);

                result.Add(polytree);
                return true;
            }

            else
            {

                // cut does not intersect the polygon, and not part of it
                // return the polygon normally
                
                PolyTree polytree = new PolyTree
                {
                    shape = basePolygonCopy
                };

                result.Add(polytree);
                return true;
            }

        }

        private static bool IsPolygonOutOfCutBounds(Polygon basePolygon, Polygon cutPolygon)
        {
            bool isPolygonBelowCut = basePolygon.Max_Y < cutPolygon.Min_Y;
            bool isPolygonAboveCut = basePolygon.Min_Y > cutPolygon.Max_Y;
            bool isPolygonLeftToCut = basePolygon.Max_X < cutPolygon.Min_X;
            bool isPolygonRightToCut = basePolygon.Min_X > cutPolygon.Max_X;
            return isPolygonAboveCut || isPolygonBelowCut || isPolygonLeftToCut || isPolygonRightToCut;
        }

        private static bool IsInsideTheCut(CutShape cutShape, Polygon basePolygon)
        {
            return basePolygon.points.All(point => cutShape.IsInside(point.Position));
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


        private static Point GetStartingPoint(Dictionary<Vector3, IntersectionPoint> intersections, Polygon basePolygon)
        {
            Point notIntersectionPoint = basePolygon.FirstOrDefault(p => !intersections.ContainsKey(p.Position));
            //Point notIntersectionPoint = basePolygon.FirstOrDefault(item => !intersections.Any(intersection => intersection.position != item.Position));
            return notIntersectionPoint;
        }

        private static void InsertPoints(ref Polygon polygon, SortedDictionary<int, List<Point>> pointsToAdd, Vector3 normal, Vector3 centroid)
        {
            int totalOffset = 0;
            foreach (var pair in pointsToAdd)
            {
                
                int index = pair.Key;


                // all points remember the point before intersection, so just grab it from anyone
                Point pointBeforeThisIntersection = pair.Value[0].previousPoint;
                List<Point> pointToAddAtIndex = pair.Value;
                Utilities.Organize(ref pointToAddAtIndex, normal, centroid);
                

                Point firstIntersection = pointToAddAtIndex[0];
                int count = pointToAddAtIndex.Count;

                // need to point to the first intersection manually
                pointBeforeThisIntersection.nextPoint = pointToAddAtIndex[0];
                polygon.Insert(index + totalOffset, firstIntersection);
                totalOffset++;

                // for intersection count (2+) until (just leave the last one)
                for (int i = 1; i < count - 1; i++)
                {
                    Point intersection = pointToAddAtIndex[i];
                    Point previousIntersection = pointToAddAtIndex[i];
                    Point nextIntersection = pointToAddAtIndex[i];


                    previousIntersection.nextPoint = intersection;
                    intersection.nextPoint = nextIntersection;

                    nextIntersection.previousPoint = intersection;
                    intersection.previousPoint = previousIntersection;

                    polygon.Insert(index + totalOffset, intersection);

                    totalOffset++;
                }

                Point lastIntersection = pointToAddAtIndex[count - 1];

                
                // need to insert last point manually
                if (count > 1)
                {
                    Point secondToLastIntersection = pointToAddAtIndex[count - 2];
                    secondToLastIntersection.nextPoint = lastIntersection;
                    lastIntersection.previousPoint = secondToLastIntersection;
                    polygon.Insert(index + totalOffset, lastIntersection);
                    totalOffset++;
                }

                // link last intersection to point after intersection
                Point pointAfterIntersection = lastIntersection.nextPoint;
                pointAfterIntersection.previousPoint = lastIntersection;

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
