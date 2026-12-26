using UnityEngine;

namespace Advanced_Graphics
{
    // Skips decals clearly outside the view; the margin covers fast camera turns within one frame.
    internal readonly struct ViewCone
    {
        private const float MarginDegrees = 15f, AlwaysNear = 40f;
        private readonly Vector3 m_Eye, m_Forward;
        private readonly float m_Cosine;

        internal ViewCone(Camera camera)
        {
            m_Eye = camera.transform.position;
            m_Forward = camera.transform.forward;
            var p = camera.projectionMatrix;
            // Half angle to the picture corner, including lens shift.
            float x = (1f + Mathf.Abs(p.m02)) / Mathf.Max(0.01f, Mathf.Abs(p.m00));
            float y = (1f + Mathf.Abs(p.m12)) / Mathf.Max(0.01f, Mathf.Abs(p.m11));
            float angle = Mathf.Atan(Mathf.Sqrt(x * x + y * y)) * Mathf.Rad2Deg + MarginDegrees;
            m_Cosine = camera.orthographic || angle >= 89f ? -1f : Mathf.Cos(angle * Mathf.Deg2Rad);
        }

        internal bool Sees(Vector3 position)
        {
            if (m_Cosine < 0f) return true;
            float x = position.x - m_Eye.x, y = position.y - m_Eye.y, z = position.z - m_Eye.z;
            float square = x * x + y * y + z * z;
            if (square < AlwaysNear * AlwaysNear) return true;
            float along = x * m_Forward.x + y * m_Forward.y + z * m_Forward.z;
            return along > 0f && along * along >= m_Cosine * m_Cosine * square;
        }
    }
}
