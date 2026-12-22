using UnityEngine;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Change gates for HUD values. Each one remembers the last value it accepted and returns
    /// false for repeats, so per-frame feed calls skip text rebuilds and allocations entirely.
    /// Value types with no heap state - safe to call every frame.
    /// </summary>
    public struct DirtyInt
    {
        int _last;
        bool _has;

        public bool Changed(int value)
        {
            if (_has && _last == value) return false;
            _last = value;
            _has = true;
            return true;
        }
    }

    /// <summary>Float version with an epsilon compare.</summary>
    public struct DirtyFloat
    {
        float _last;
        bool _has;

        public bool Changed(float value)
        {
            if (_has && Mathf.Abs(_last - value) < 0.0001f) return false;
            _last = value;
            _has = true;
            return true;
        }
    }

    /// <summary>String version; use when the formatted text is already cheap to build.</summary>
    public struct DirtyString
    {
        string _last;

        public bool Changed(string value)
        {
            if (string.Equals(_last, value)) return false;
            _last = value;
            return true;
        }
    }
}
