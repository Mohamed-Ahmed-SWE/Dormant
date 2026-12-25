using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>
    /// Root motion of every Fragment clip, sampled in the editor (creature space: +Z forward, metres, degrees).
    /// The FBX rig is Z-up, which makes Unity's own root-motion extraction use the wrong axes, so the boss
    /// moves itself from this table and pins the Root bone in place every frame instead.
    /// </summary>
    [CreateAssetMenu(menuName = "Dormant/Fragment Motion Table")]
    public sealed class FragmentMotion : ScriptableObject
    {
        [Serializable]
        public sealed class Track
        {
            public string clip;
            public float fps = 30f;
            public float length;
            public bool loop;
            public Vector3[] pos;   // ground offset of the Root bone from the clip's first frame (creature space)
            public float[] yaw;     // accumulated yaw (degrees, + = turning right / clockwise from above)

            public void Sample(float time, out Vector3 p, out float y)
            {
                if (pos == null || pos.Length == 0) { p = Vector3.zero; y = 0f; return; }
                float f = Mathf.Clamp(time * fps, 0f, pos.Length - 1);
                int i = Mathf.Min((int)f, pos.Length - 2 < 0 ? 0 : pos.Length - 2);
                float t = f - i;
                if (pos.Length == 1) { p = pos[0]; y = yaw[0]; return; }
                p = Vector3.Lerp(pos[i], pos[i + 1], t);
                y = Mathf.Lerp(yaw[i], yaw[i + 1], t);
            }
        }

        public List<Track> tracks = new List<Track>();
        Dictionary<string, Track> _map;

        public Track Get(string clip)
        {
            if (_map == null)
            {
                _map = new Dictionary<string, Track>();
                foreach (var t in tracks) if (t != null && !string.IsNullOrEmpty(t.clip)) _map[t.clip] = t;
            }
            return _map.TryGetValue(clip, out var tr) ? tr : null;
        }
    }
}
