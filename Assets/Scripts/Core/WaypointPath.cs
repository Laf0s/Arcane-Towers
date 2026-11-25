using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    public class WaypointPath : MonoBehaviour
    {
        [Header("Точки маршруту")]
        public List<Transform> waypoints = new List<Transform>();
        public Color gizmoColor = Color.cyan;

        public List<Transform> Waypoints => waypoints;

        private void OnDrawGizmos()
        {
            if (waypoints == null || waypoints.Count < 2) return;

            Gizmos.color = gizmoColor;
            for (int i = 0; i < waypoints.Count; i++)
            {
                if (waypoints[i] == null) continue;

                Gizmos.DrawSphere(waypoints[i].position, 0.35f);
                if (i < waypoints.Count - 1 && waypoints[i + 1] != null)
                {
                    Gizmos.DrawLine(waypoints[i].position, waypoints[i + 1].position);
                }
            }
        }
    }
}
