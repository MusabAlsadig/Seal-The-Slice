using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SealTheSlice
{
    public abstract class CuttableObject : MonoBehaviour
    {
        [SerializeField]
        private MeshFilter meshFilter;
        [SerializeField]
        private MeshPolygonsHolder meshPolygonsHolder;

        public bool BeenCuted { get; private set; }

        public Mesh SharedMesh => meshFilter.sharedMesh;

        public VertexMesh VertexMesh => meshPolygonsHolder.VertexMesh;
        public List<Polygon> Polygons => meshPolygonsHolder.Polygons;

        public Bounds OriginalBounds { get; private set; }

        public abstract CuttableRootObject Root { get; }

        protected void OnValidate()
        {
            meshFilter = GetComponent<MeshFilter>();
            meshPolygonsHolder = GetComponent<MeshPolygonsHolder>();
            OriginalBounds = SharedMesh.bounds;
        }



        public void AfterCutCleanup()
        {
            string undoLable = "Cut " + name;

            Undo.RecordObject(gameObject, undoLable);
            name += " (sliced)";
            BeenCuted = true;
            if (Application.isPlaying)
            {
                Destroy(meshFilter);
                Destroy(GetComponent<Collider>());
                Destroy(GetComponent<MeshRenderer>());
                Destroy(this);
            }
            else
            {
                Undo.DestroyObjectImmediate(meshFilter);
                Undo.DestroyObjectImmediate(GetComponent<Collider>());
                Undo.DestroyObjectImmediate(GetComponent<MeshRenderer>());
                Undo.DestroyObjectImmediate(this);
            }
        }

        public void RefreashMesh()
        {
            meshPolygonsHolder.RefreashMesh();
        }


    }
}