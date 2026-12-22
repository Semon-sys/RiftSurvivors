using RiftSurvivors.Gameplay;
using UnityEngine;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Menu presentation: keeps the 3D warrior centred and orbits the menu camera a full
    /// 360 degrees around it, Megabonk-style. Runs only while the director is in the Menu
    /// state, so the gameplay camera and the run itself are never touched.
    /// </summary>
    public sealed class MenuCameraOrbit : MonoBehaviour
    {
        /// <summary>Orbit speed; 22 deg/s is one revolution every ~16 seconds.</summary>
        public float DegreesPerSecond = 22f;
        public float MenuPitch = 18f;
        public float MenuDistance = 7.5f;

        CameraRig _rig;
        bool _wasMenu;

        /// <summary>
        /// Installs the orbit once per play session. Keeping it self-installing means the
        /// menu camera work stays entirely inside the UI assembly, with no edit needed in
        /// GameDirector or the camera rig's owner.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<MenuCameraOrbit>() != null) return;
            new GameObject("MenuCameraOrbit").AddComponent<MenuCameraOrbit>();
        }

        void Update()
        {
            GameDirector director = GameDirector.I;
            bool menu = director != null && director.Current == GameDirector.State.Menu;
            if (!menu)
            {
                _wasMenu = false;
                return;
            }

            if (_rig == null) _rig = FindAnyObjectByType<CameraRig>();
            if (_rig == null) return;

            if (!_wasMenu)
            {
                _wasMenu = true;
                // The pivot sits a little left of the warrior so it frames to the right of
                // the centred menu stack. The offset is applied in camera space, so the
                // warrior keeps that screen position through the whole 360 orbit.
                _rig.PivotOffset = new Vector3(-2.6f, 0f, 0f);
                _rig.Pitch = MenuPitch;
                _rig.Distance = Mathf.Clamp(MenuDistance, _rig.MinDistance, _rig.MaxDistance);
            }

            _rig.Yaw += DegreesPerSecond * Time.unscaledDeltaTime;
        }
    }
}
