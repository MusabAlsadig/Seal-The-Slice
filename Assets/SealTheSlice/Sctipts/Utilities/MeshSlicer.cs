using SealTheSlice.Extentions;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace SealTheSlice
{
    internal static class MeshSlicer
    {

        public static CutResult SeperateByCut_Repolygon(CuttableObject cuttable, CutterBase cutter)
        {
            Stopwatch stopwatch = new Stopwatch();
            stopwatch.Start();
            MatrixTranslator matrixTranslator = new MatrixTranslator(cuttable.transform, cutter.transform);
            cuttable.RefreashMesh();
            VertexMesh mesh = cuttable.VertexMesh;
            matrixTranslator.MoveAround(mesh);
            Polygon cut = cutter.ToPolygon();

            Debug.Log("time to prepare polygons \n" + stopwatch.Elapsed);
            stopwatch.Restart();

            foreach (var polygon in cuttable.Polygons)
            {
                polygon.RemakePlane();
            }

            Debug.Log("time to remake planes \n" + stopwatch.Elapsed);
            stopwatch.Restart();


            VertexMesh cuttedMesh = new VertexMesh();
            foreach (var polygon in cuttable.Polygons)
            {

                Polygon basePolygonCopy = polygon.Copy();
                Polygon cutCopy = cut.Copy();

                if (basePolygonCopy.direction == cutCopy.direction)
                {
                    cutCopy.Reverse();
                }



                if (PolygonMerger.TryMergePolygons(basePolygonCopy, cutCopy, out List<PolyTree> mergedPolygons, cutter.GetShape()))
                {

                    foreach (var mergedPolygon in mergedPolygons)
                    {
                        foreach (var triangle in EarClipper.FillPolygoneTree(mergedPolygon))
                        {
                            cuttedMesh.AddTriangle(triangle);
                        }
                    }
                }
            }


            Debug.Log("time to cut the mesh \n" + stopwatch.Elapsed);
            stopwatch.Restart();
            // old code
            //VertexMesh insideMesh = new VertexMesh();
            //FillTheInside(cuttedMesh, cut.direction == PolygonDirection.Clockwise, cutter.GetShape(), insideMesh);
            FillTheInside(cuttedMesh, cut.direction == PolygonDirection.Clockwise, cutter.GetShape());

            Bounds translatedBounds = matrixTranslator.MoveAround(cuttable.OriginalBounds);
            List<VertexData> innerVertices = new List<VertexData>();

            foreach (var triangle in cuttedMesh.SubMeshTriangles[0])
            {
                innerVertices.Add(triangle.vertexA);
                innerVertices.Add(triangle.vertexB);
                innerVertices.Add(triangle.vertexC);
            }
            FixMeshUVs(innerVertices, translatedBounds);


            matrixTranslator.ReturnNormal(cuttedMesh);
            //matrixTranslator.ReturnNormal(insideMesh);

            // return original back to normal for future use
            matrixTranslator.ReturnNormal(mesh);

            GameObject outsideObject = CloneObject(cuttable, cuttedMesh, "outside", false, cutter.Material);
            //GameObject insideObjectFill = CloneObject(cuttable, insideMesh, "inside");
            outsideObject.transform.SetParent(cuttable.transform, false);
            //insideObjectFill.transform.SetParent(cuttable.transform, false);

            if (cutter.Material != null)
            {
                Material m = new Material(cutter.Material);
              //  insideObjectFill.AddComponent<CutFillEffect>().Setup(cutter.FadeTime, m);
            }

            Debug.Log("time for finishing up \n" + stopwatch.Elapsed);
            return new CutResult();
        }

        /// <summary>
        /// Cast the cut in both sides of the mesh, then ear clip the hole and add the new triangles to the mesh.<br/>
        /// <b>Pros:</b> it's pretty fast <br/>
        /// <b>Cons:</b> doesn't cut the sides of the mesh, and can't cut if part of the cut interlap with another hole
        /// </summary>
        /// <param name="cuttable"></param>
        /// <param name="cutter"></param>
        /// <returns></returns>
        public static CutResult SeperateByCut_InsertWithEarClipper(CuttableObject cuttable, CutterBase cutter)
        {
            MatrixTranslator matrixTranslator = new MatrixTranslator(cuttable.transform, cutter.transform);
            VertexMesh mesh = new VertexMesh(cuttable.SharedMesh);
            matrixTranslator.MoveAround(mesh);
            Polygon cut = cutter.ToPolygon();
            cut.Refresh();

            List<Triangle> trianglesSurroundingHole_front = new List<Triangle>();
            List<Triangle> trianglesSurroundingHole_back = new List<Triangle>();


            foreach (var triangle in mesh.Triangles)
            {
                if (cut.IsAroundTheShape(triangle) || cut.IsInsideTheShape(triangle))
                {
                    if (triangle.Normal.z > 0)
                        trianglesSurroundingHole_front.Add(triangle);
                    else if (triangle.Normal.z < 0)
                        trianglesSurroundingHole_back.Add(triangle);
                }
            }

            Polygon frontCut = cut.Copy();
            Polygon backCut = cut.Copy();
            backCut.Reverse();
            InsertCutInFace(mesh, frontCut, trianglesSurroundingHole_front);
            InsertCutInFace(mesh, backCut, trianglesSurroundingHole_back);

            VertexMesh cutsMesh = new VertexMesh();

            foreach (var triangle in EarClipper.FillSimplePolygon(frontCut))
            {
                cutsMesh.AddTriangle(triangle);
            }
            foreach (var triangle in EarClipper.FillSimplePolygon(backCut))
            {
                cutsMesh.AddTriangle(triangle);
            }

            VertexMesh insideMesh = new VertexMesh();
            FillTheInside(cutsMesh, cut.direction == PolygonDirection.Clockwise, cutter.GetShape(), insideMesh);

            Bounds translatedBounds = matrixTranslator.MoveAround(cuttable.OriginalBounds);
            FixMeshUVs(insideMesh.Vertices, translatedBounds);


            matrixTranslator.ReturnNormal(mesh);
            matrixTranslator.ReturnNormal(insideMesh);

            GameObject outsideObject = CloneObject(cuttable, mesh, "outside");
            GameObject insideObjectFill = CloneObject(cuttable, insideMesh, "inside");
            outsideObject.transform.SetParent(cuttable.transform, false);
            insideObjectFill.transform.SetParent(cuttable.transform, false);

            if (cutter.Material != null)
            {
                Material m = new Material(cutter.Material);
                insideObjectFill.AddComponent<CutFillEffect>().Setup(cutter.FadeTime, m);
            }

            return new CutResult();

        }

        private static GameObject CloneObject(CuttableObject baseObject, VertexMesh submesh, string name, bool isSeperateObject = false, Material extraMaterial = null)
        {
            string undoLable = "Cut " + baseObject.name;

            Mesh mesh = submesh.ToMesh();
            mesh.RecalculateBounds();

            mesh.name = baseObject.name + " cut ";
            GameObject submeshObject = new GameObject($"{baseObject.name} {name}");
            Undo.RegisterCreatedObjectUndo(submeshObject, undoLable);

            var meshCollider = submeshObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = mesh;
            meshCollider.convex = true;
            submeshObject.AddComponent<MeshFilter>().sharedMesh = mesh;

            if (extraMaterial != null)
            {
                List<Material> materials = new List<Material>(baseObject.GetComponent<MeshRenderer>().materials);
                materials.Add(extraMaterial);
                submeshObject.AddComponent<MeshRenderer>().materials = materials.ToArray();
            }
            else
                submeshObject.AddComponent<MeshRenderer>().materials = baseObject.GetComponent<MeshRenderer>().materials;

            if (isSeperateObject)
                submeshObject.AddComponent<CuttableRootObject>();
            else
                submeshObject.AddComponent<SlicedObject>().Setup(baseObject.Root);

            return submeshObject;
        }


        private static void FillTheInside(VertexMesh mesh, bool isPositive, CutShape cut, VertexMesh otherMeshToPutInto = null)
        {
            Dictionary<LimitedPlane, List<VertexData>> newVertices = new Dictionary<LimitedPlane, List<VertexData>>();
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                // check all vertices and assigne them with the plane which cut them
                if (cut.TryGetPlanesThatCross(mesh.Vertices[i], out List<LimitedPlane> planes))
                {

                    foreach (var plane in planes)
                    {
                        // to ensure sure no null errors happen
                        if (!newVertices.ContainsKey(plane))
                            newVertices.Add(plane, new List<VertexData>());

                        newVertices[plane].Add(mesh.Vertices[i].Copy());
                    }
                }
            }


            List<Triangle> innerTriangles = new List<Triangle>();
            foreach (var pair in newVertices)
            {
                LimitedPlane plane = pair.Key;
                List<VertexData> vertices = pair.Value;

                Utilities.Organize(ref vertices, plane.Plane.normal);

                innerTriangles.AddRange(GenerateTrianglesForPlane(isPositive, plane.Plane.normal, vertices));
            }


            if (otherMeshToPutInto != null)
            {
                foreach (var triangle in innerTriangles)
                {
                    otherMeshToPutInto.AddTriangle(triangle);
                }
            }
            else
            {
                mesh.AddSubMesh(innerTriangles);
            }
        }

        #region Inside Filling
        private static List<Triangle> GenerateTrianglesForPlane(bool isPositive, Vector3 cutNormal, List<VertexData> pointsAlongPlane)
        {
            List<Triangle> triangles = new List<Triangle>();
            Vector3 centerPoint = Vector3.zero;
            foreach (var vertex in pointsAlongPlane)
            {
                centerPoint += vertex.position;
            }
            centerPoint /= pointsAlongPlane.Count;


            VertexData halfway = new VertexData(-1, centerPoint, cutNormal, -Vector2.one);

            for (int i = 0; i < pointsAlongPlane.Count; i++)
            {
                int nextindex = i + 1 < pointsAlongPlane.Count ? i + 1 : 0;
                VertexData firstVertex = pointsAlongPlane[i];
                VertexData secondVertex = pointsAlongPlane[nextindex];

                Vector3 normal = ComputeNormal(halfway, secondVertex, firstVertex);

                float dot = Vector3.Dot(normal, cutNormal);

                Triangle triangle;
                if (dot > 0)
                {
                    //used if calculated normal aligns with plane normal
                    if (isPositive)
                        triangle = new Triangle(firstVertex.CloneWithNormal(-cutNormal), secondVertex.CloneWithNormal(-cutNormal), halfway.CloneWithNormal(-cutNormal));
                    else
                        triangle = new Triangle(secondVertex.CloneWithNormal(cutNormal), firstVertex.CloneWithNormal(cutNormal), halfway.CloneWithNormal(cutNormal));

                }
                else
                {
                    //used if calculated normal is opposite to plane normal
                    if (isPositive)
                        triangle = new Triangle(secondVertex.CloneWithNormal(-cutNormal), firstVertex.CloneWithNormal(-cutNormal), halfway.CloneWithNormal(-cutNormal));
                    else
                        triangle = new Triangle(firstVertex.CloneWithNormal(cutNormal), secondVertex.CloneWithNormal(cutNormal), halfway.CloneWithNormal(cutNormal));
                }

                triangles.Add(triangle);
            }

            return triangles;
        }

        private static void FixMeshUVs(List<VertexData> vertices, Bounds? customBounds = null, bool makeSquareUV = true)
        {
            Bounds bounds;
            if (customBounds.HasValue)
                bounds = customBounds.Value;
            else
            {
                Vector3 min = Vector3.one * float.MaxValue;
                Vector3 max = Vector3.one * float.MinValue;
                foreach (var v in vertices)
                {
                    min = Vector3.Min(v.position, min);
                    max = Vector3.Max(v.position, max);
                }

                bounds = new Bounds(min, max);
            }

            Vector3 totalDistance = bounds.size;

            if (makeSquareUV)
            {
                totalDistance = Vector3.one * totalDistance.HighestValue();
            }

            Vector3 minPoint = bounds.min;
            foreach (var vertex in vertices)
            {
                Vector3 distance = vertex.position - minPoint;

                // first axis is always (z) in this cut calculations
                Axis secondUVAxis;
                if (Mathf.Abs(vertex.normal.x) < Mathf.Abs(vertex.normal.y))
                    secondUVAxis = Axis.x;
                else
                    secondUVAxis = Axis.y;

                float zRatio = distance.z / totalDistance.z;
                float secondRatio = distance.Value(secondUVAxis) / totalDistance.Value(secondUVAxis);
                vertex.uv.x = Mathf.Lerp(0, 1, zRatio);
                vertex.uv.y = Mathf.Lerp(0, 1, secondRatio);
            }
        }


        private static Vector3 ComputeNormal(VertexData a, VertexData b, VertexData c)
        {
            Vector3 sideL = b.position - a.position;
            Vector3 sideR = c.position - a.position;

            Vector3 normal = Vector3.Cross(sideL, sideR);

            return normal.normalized;
        }
        #endregion




        private static void InsertCutInFace(VertexMesh mesh, Polygon hole, List<Triangle> trianglesSurroundingHole)
        {
            trianglesSurroundingHole.ForEach(t => mesh.RemoveTriangle(t));

            // raycast the hole forward into valid triangles
            foreach (var point in hole.points)
            {
                foreach (var triangle in trianglesSurroundingHole)
                {
                    if (EarClipper.IsPointInTriangle(point, triangle))
                    {
                        triangle.TryRaycastVertexIntoThisTriangle(point.vertex, Vector3.forward);
                        triangle.TryRaycastVertexIntoThisTriangle(point.vertex, Vector3.back);
                        break; // each point can only be inside 1 triangle, move to next point
                    }
                }

            }

            Polygon polygone = Utilities.CreatePolygon(trianglesSurroundingHole, out List<Edge> multiNormalEdges);


            List<Point> points = new List<Point>(hole.points);
            foreach (var point in points)
            {
                foreach (var edge in multiNormalEdges)
                {
                    if (Utilities.TryFindIntersectionPoint(edge.a.position, edge.b.position, point.Position, point.nextPoint.Position, out Vector3 intersection))
                    {
                        VertexData intersectionVertex = new VertexData(-1, intersection, edge.Normal, edge.UV);
                        int holeIndex = hole.points.IndexOf(point);
                        hole.points.Insert((holeIndex + 1) % hole.PointsCount, new Point(intersectionVertex));
                    }
                }

            }

            // get all normals
            List<Vector3> normals = new List<Vector3>();
            foreach (var point in polygone)
            {
                if (!normals.Contains(point.vertex.normal))
                    normals.Add(point.vertex.normal);
            }

            // seperate shapes by normals
            foreach (var normal in normals)
            {
                List<VertexData> subPolygon = new List<VertexData>();
                foreach (var point in polygone)
                {
                    if (point.vertex.normal == normal)
                        subPolygon.Add(point.vertex);
                }

                List<VertexData> subHole = new List<VertexData>();
                foreach (var point in hole)
                {
                    if (point.vertex.normal == normal)
                        subHole.Add(point.vertex);
                }


                PolyTree polyTree = new PolyTree();
                polyTree.shape = new Polygon(subPolygon);
                polyTree.AddChild(new Polygon(subHole));


                foreach (var trianlge in EarClipper.FillPolygoneTree(polyTree))
                {
                    mesh.AddTriangle(trianlge);
                }

            }
        }


        #region Old (not used) methods


        /// <summary>
        /// cut the shape as planes, one at a time <br/>
        /// <b>Pros:</b> it's very accurate and can handle any shape <br/>
        /// <b>Cons:</b> Lag on complex meshes or after few cuts; since it introduces may too many vertices with each cut.
        /// </summary>
        public static CutResult SeperateByCut(CuttableObject cuttable, CutterBase cutter)
        {
            MatrixTranslator matrixTranslator = new MatrixTranslator(cuttable.transform, cutter.transform);
            VertexMesh mesh = new VertexMesh(cuttable.SharedMesh);
            matrixTranslator.MoveAround(mesh);
            CutShape cut = cutter.GetShape();

            foreach (var plane in cut.planes)
            {
                SliceMeshWithPlane(ref mesh, plane.Plane);
            }

            VertexMesh insideMesh = new VertexMesh();
            VertexMesh outsideMesh = new VertexMesh();
            foreach (var triangle in mesh.Triangles)
            {
                if (cut.IsInside(triangle))
                    insideMesh.AddTriangle(triangle);
                else
                    outsideMesh.AddTriangle(triangle);
            }

            VertexMesh insideMeshFill = new VertexMesh();
            VertexMesh outsideMeshFill = new VertexMesh();
            FillTheInside(insideMesh, true, cut, insideMeshFill);
            FillTheInside(outsideMesh, false, cut, outsideMeshFill);

            Bounds translatedBounds = matrixTranslator.MoveAround(cuttable.OriginalBounds);
            FixMeshUVs(insideMeshFill.Vertices, translatedBounds);
            FixMeshUVs(outsideMeshFill.Vertices, translatedBounds);

            GameObject insideObject;
            if (cutter.KeepInside)
            {
                matrixTranslator.ReturnNormal(insideMesh);
                insideObject = CloneObject(cuttable, insideMesh, "inside");
            }
            else
                insideObject = null;

            GameObject insideObjectFill;
            if (cutter.KeepInside)
            {
                matrixTranslator.ReturnNormal(insideMeshFill);
                insideObjectFill = CloneObject(cuttable, insideMeshFill, "inside fill");
            }
            else
                insideObjectFill = null;


            matrixTranslator.ReturnNormal(outsideMesh);
            matrixTranslator.ReturnNormal(outsideMeshFill);
            GameObject outsideObject = CloneObject(cuttable, outsideMesh, "outside");
            GameObject outsideObjectFill = CloneObject(cuttable, outsideMeshFill, "outside fill");


            if (cutter.Material != null)
            {
                Material m = new Material(cutter.Material);
                if (cutter.KeepInside)
                    insideObjectFill.AddComponent<CutFillEffect>().Setup(cutter.FadeTime, m);

                outsideObjectFill.AddComponent<CutFillEffect>().Setup(cutter.FadeTime, m);
            }

            var result = new CutResult(outsideObject, insideObject, outsideObjectFill, insideObjectFill);

            // reparent to base object
            foreach (var subobject in result)
            {
                subobject.transform.SetParent(cuttable.transform, false);
            }

            if (cutter.KeepInside)
                insideObjectFill.transform.SetParent(insideObject.transform);

            outsideObjectFill.transform.SetParent(outsideObject.transform);

            return result;
        }


        private static void SliceMeshWithPlane(ref VertexMesh mesh, Plane plane)
        {
            List<Triangle> trianglesToRemove = new List<Triangle>();
            List<Triangle> trianglesToAdd = new List<Triangle>();
            foreach (var triangle in mesh.Triangles)
            {
                VertexData vertexA = triangle.vertexA;
                VertexData vertexB = triangle.vertexB;
                VertexData vertexC = triangle.vertexC;

                bool isABSameSide = plane.SameSide(vertexA.position, vertexB.position);
                bool isBCSameSide = plane.SameSide(vertexB.position, vertexC.position);

                // this tringle is outside this plane, just leave it
                if (isABSameSide && isBCSameSide)
                    continue;

                // this tringle cross this plane, need to edit it
                trianglesToRemove.Add(triangle);
                VertexData intersectionD;
                VertexData intersectionE;

                if (isABSameSide)
                {
                    intersectionD = mesh.CreateIntersectionVertex(vertexA, vertexC, plane);
                    intersectionE = mesh.CreateIntersectionVertex(vertexB, vertexC, plane);

                    trianglesToAdd.Add(new Triangle(vertexA, vertexB, intersectionE));
                    trianglesToAdd.Add(new Triangle(vertexA, intersectionE, intersectionD));
                    trianglesToAdd.Add(new Triangle(intersectionE, vertexC, intersectionD));
                }
                else if (isBCSameSide)
                {
                    intersectionD = mesh.CreateIntersectionVertex(vertexB, vertexA, plane);
                    intersectionE = mesh.CreateIntersectionVertex(vertexC, vertexA, plane);

                    trianglesToAdd.Add(new Triangle(vertexB, vertexC, intersectionE));
                    trianglesToAdd.Add(new Triangle(vertexB, intersectionE, intersectionD));
                    trianglesToAdd.Add(new Triangle(intersectionE, vertexA, intersectionD));
                }
                else
                {
                    intersectionD = mesh.CreateIntersectionVertex(vertexA, vertexB, plane);
                    intersectionE = mesh.CreateIntersectionVertex(vertexC, vertexB, plane);

                    trianglesToAdd.Add(new Triangle(vertexA, intersectionE, vertexC));
                    trianglesToAdd.Add(new Triangle(intersectionD, intersectionE, vertexA));
                    trianglesToAdd.Add(new Triangle(vertexB, intersectionE, intersectionD));
                }
            }

            foreach (var triangle in trianglesToRemove)
            {
                mesh.RemoveTriangle(triangle);
            }
            foreach (var triangle in trianglesToAdd)
            {
                mesh.AddTriangle(triangle);
            }
        }

        private static Vector3 GetHalfwayPoint(List<VertexData> pointsAlongPlane)
        {
            if (pointsAlongPlane.Count > 0)
            {
                Vector3 firstPoint = pointsAlongPlane[0].position;
                Vector3 furthestPoint = Vector3.zero;
                float distance = 0f;

                for (int index = 0; index < pointsAlongPlane.Count; index++)
                {
                    Vector3 point = pointsAlongPlane[index].position;
                    float currentDistance = 0f;
                    currentDistance = Vector3.Distance(firstPoint, point);

                    if (currentDistance > distance)
                    {
                        distance = currentDistance;
                        furthestPoint = point;
                    }
                }

                return Vector3.Lerp(firstPoint, furthestPoint, 0.5f);
            }
            else
            {
                return Vector3.zero;
            }
        }

        private static void AddVerticesTouchingTriangle(ref List<VertexData> vertices, Triangle triangle, ref List<Triangle> trianglesToSearch, ref List<Triangle> currentTriangles)
        {

            for (int i = 0; i < 3; i++)
            {
                VertexData vertex = triangle[i];
                if (!vertices.Contains(vertex))
                    vertices.Add(vertex);

                Triangle t = trianglesToSearch.Find(t => t.Containt(vertex.position));
                if (t != null)
                {

                    trianglesToSearch.Remove(t);
                    currentTriangles.Add(t);
                    AddVerticesTouchingTriangle(ref vertices, t, ref trianglesToSearch, ref currentTriangles);
                }
            }
        }

        private static Dictionary<Vector3, Polygon> SeperateByNormals(List<VertexData> verts)
        {
            Dictionary<Vector3, Polygon> polygons = new Dictionary<Vector3, Polygon>();
            foreach (var v in verts)
            {
                if (polygons.ContainsKey(v.normal))
                    polygons[v.normal].points.Add(new Point(v));
                else
                {
                    Polygon p = new Polygon();
                    p.points.Add(new Point(v));
                    polygons.Add(v.normal, p);
                }
            }

            foreach (Polygon p in polygons.Values)
            {
                p.Refresh();
            }

            return polygons;
        }

        private static Dictionary<Vector3, List<Triangle>> SeperateByNormals(List<Triangle> triangles)
        {
            Dictionary<Vector3, List<Triangle>> result = new Dictionary<Vector3, List<Triangle>>();
            foreach (var t in triangles)
            {
                if (result.ContainsKey(t.Normal))
                    result[t.Normal].Add(t);
                else
                {
                    result.Add(t.Normal, new List<Triangle>() { t });
                }
            }

            return result;
        }

        #endregion

    }
}