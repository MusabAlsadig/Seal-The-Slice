using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SealTheSlice.Utilities;

namespace SealTheSlice
{
    /// <summary>
    /// should be turned into planer polygon
    /// </summary>
    [System.Serializable]
    public class Polygon : IEnumerable<Point>
    {
        public List<Point> points;

        public PolygonDirection direction;

        private float min_X;
        private float max_X;
        private float min_Y;
        private float max_Y;

        private Plane plane;

        private Vector3 centeroid;

        public Vector3 Centeroid => centeroid;
        public Vector3 Normal => plane.normal;

        public float Min_X => min_X;
        public float Max_X => max_X;
        public float Min_Y => min_Y;
        public float Max_Y => max_Y;

        public Plane Plane => plane;
        public Polygon Copy()
        {
            Polygon copy = new Polygon();

            foreach (Point p in points)
            {
                copy.points.Add(p.Copy());
            }

            copy.plane = plane;

            copy.Refresh();

            return copy;
        }

        public Point this[int i] => points[i];

        public int PointsCount => points.Count;

        public Polygon()
        {
            points = new List<Point>();
        }

        public Polygon(List<VertexData> vertices, Plane plane)
        {
            points = vertices.ConvertAll(v => new Point(v));
            this.plane = plane;
            Refresh();

        }
        public Polygon(List<VertexData> vertices)
        {
            points = vertices.ConvertAll(v => new Point(v));
            Refresh();
        }

        public Polygon(List<Point> points)
        {
            this.points = points;
            Refresh();
        }

        public void RemakePlane()
        {
            Point firstPoint = points[0];
            plane = new Plane(firstPoint.vertex.normal, firstPoint.Position);
        }

        public void Reverse()
        {
            points.Reverse();
            Refresh();
        }

        public void Refresh()
        {
            RecalculateBounds();

            // also calculate area
            direction = GetPolygonDirection(points);

            RelinkPoints();

            if (plane != null)
                centeroid = Utilities.GetCentroid(points, Normal);
        }

        public void RelinkPoints()
        {
            for (int i = 0; i < points.Count; i++)
            {
                int lastIndex = i - 1;
                if (lastIndex < 0)
                    lastIndex = points.Count - 1;

                Point currentPoint = points[i];
                currentPoint.previousPoint = points[lastIndex];
                currentPoint.nextPoint = points[(i + 1) % points.Count];
            }
        }

        public void Insert(int index, Point p)
        {
            points.Insert(index, p);
        }

        public void Remove(Point p)
        {
            points.Remove(p);
        }

        public Vector2 GetUVFor(VertexData castedVertex)
        {
            Vector2 uv = Vector2.zero;
            float totalweight = 0;
            foreach (var point in points)
            {
                float distance = Vector3.Distance(castedVertex.position, point.Position);
                uv += point.vertex.uv * distance;

                totalweight += distance;
            }

            uv /= totalweight;
            return uv;
        }

        public bool IsAroundTheShape(Triangle triangle)
        {
            bool IsSameSideX = IsSameSide_X(triangle);
            bool IsSameSideY = IsSameSide_Y(triangle);

            return !IsSameSideX && !IsSameSideY;
        }

        public bool IsInsideTheShape(Triangle triangle)
        {
            for (int i = 0; i < 3; i++)
            {
                VertexData v = triangle[i];
                if (WithinBounds(v.position))
                    return true;
            }

            return false;
        }

        public bool IsWithinBounds(Vector2 position)
        {
            return WithinBounds(position);
        }

        

        private bool WithinBounds(Vector2 position)
        {
            if (position.x > max_X)
                return false;
            else if (position.x < min_X)
                return false;

            else if (position.y > max_Y)
                return false;
            else if (position.y < min_Y)
                return false;

            else
                return true;
        }

        public bool Intersect(Triangle triangle)
        {
            foreach (Point p in points)
            {

                for (int i = 0; i < 3; i++)
                {

                    if (Utilities.TryFindIntersectionPoint(triangle[i].position, triangle[(i + 1) % 3].position, p.Position, p.nextPoint.Position, out _))
                        return true;
                }

            }

            return false;
        }

        public void RecalculateBounds()
        {
            min_X = float.PositiveInfinity;
            min_Y = float.PositiveInfinity;
            max_X = float.NegativeInfinity;
            max_Y = float.NegativeInfinity;

            foreach (var point in points)
            {
                if (point.Position.x < min_X)
                    min_X = point.Position.x;
                if (point.Position.y < min_Y)
                    min_Y = point.Position.y;
                if (point.Position.x > max_X)
                    max_X = point.Position.x;
                if (point.Position.y > max_Y)
                    max_Y = point.Position.y;
            }
        }

        private bool IsSameSide_X(Triangle triangle)
        {
            Side sideA = GetSide(triangle.vertexA.position.x, min_X, max_Y);
            Side sideB = GetSide(triangle.vertexB.position.x, min_X, max_Y);
            Side sideC = GetSide(triangle.vertexC.position.x, min_X, max_Y);


            return sideA == sideB && sideB == sideC;
        }

        private bool IsSameSide_Y(Triangle triangle)
        {
            Side sideA = GetSide(triangle.vertexA.position.y, min_Y, max_Y);
            Side sideB = GetSide(triangle.vertexB.position.y, min_Y, max_Y);
            Side sideC = GetSide(triangle.vertexC.position.y, min_Y, max_Y);


            return sideA == sideB && sideB == sideC;
        }


        private Side GetSide(float value, float min, float max)
        {

            Side side;
            if (value < min)
                side = Side.Negative;
            else if (value > max)
                side = Side.Positive;
            else
                side = Side.Inside;

            return side;
        }

        public IEnumerator<Point> GetEnumerator()
        {
            for (int i = 0; i < points.Count; i++)
            {
                yield return points[i];
            }
        }


        IEnumerator IEnumerable.GetEnumerator()
        {
            throw new System.NotImplementedException();
        }


        private enum Side
        {
            Positive,
            Negative,
            Inside,
        }
    }
}