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
        public List<Polygon> Polygons => polygons;

        public VertexMesh VertexMesh => vertexMesh;

        protected void OnValidate()
        {
            meshFilter = GetComponent<MeshFilter>();
        }

        [Button]
        public void RefreashMesh()
        {
            vertexMesh = new VertexMesh(meshFilter.sharedMesh);
            PullPolygons();
        }

        [Button]
        private void PullPolygons()
        {
            polygons = new List<Polygon>();

            if (vertexMesh == null)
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
                Plane plane = pair.Key;
                List<VertexData> vertices = pair.Value;
                Vector3 normal = pair.Key.normal;
                Utilities.OrganizeAndRemoveDuplicates(ref vertices, normal);
                polygons.Add(new Polygon(vertices, plane));
            }
        }

        private Plane CreatePlane(Triangle triangle)
        {
            return new Plane(triangle.vertexA.position, triangle.vertexB.position, triangle.vertexC.position);
        }
    }

}