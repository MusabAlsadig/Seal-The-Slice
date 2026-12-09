using Sirenix.OdinInspector;
using System.Collections.Generic;
using UnityEngine;

namespace SealTheSlice
{
    public class MeshPolygonsHolder : MonoBehaviour
    {
        [SerializeField]
        private MeshFilter meshFilter;

        private List<Polygon> polygons;
        private VertexMesh vertexMesh;
        public List<Polygon> Polygons
        {
            get
            {
                if (polygons == null)
                {
                    PullPolygons();
                }
                return polygons;
            }
        }

        public VertexMesh VertexMesh
        {
            get
            {
                if (vertexMesh == null)
                {
                    PullPolygons();
                }
                return vertexMesh;
            }
        }

        protected void OnValidate()
        {
            meshFilter = GetComponent<MeshFilter>();
        }

        [Button]
        private void PullPolygons()
        {
            polygons = new List<Polygon>();
            vertexMesh = new VertexMesh(meshFilter.sharedMesh);

            var verticesAlongPlanes = new Dictionary<Plane, List<VertexData>>();

            foreach (var triangle in vertexMesh.Triangles)
            {
                Plane plane = CreatePlane(triangle);

                if (!verticesAlongPlanes.ContainsKey(plane))
                {
                    verticesAlongPlanes.Add(plane, new List<VertexData> { triangle.vertexA, triangle.vertexB, triangle.vertexC });
                }
                else
                {
                    verticesAlongPlanes[plane].Add(triangle.vertexA);
                    verticesAlongPlanes[plane].Add(triangle.vertexB);
                    verticesAlongPlanes[plane].Add(triangle.vertexC);
                }
            }

            foreach (var pair in verticesAlongPlanes)
            {
                List<VertexData> vertices = pair.Value;
                Vector3 normal = pair.Key.normal;
                Utilities.OrganizeAndRemoveDuplicates(ref vertices, normal);
                polygons.Add(new Polygon(vertices));
            }
        }

        private Plane CreatePlane(Triangle triangle)
        {
            return new Plane(triangle.vertexA.position, triangle.vertexB.position, triangle.vertexC.position);
        }
    }

}