"""Blender startup script: enable the Agent Blender Bridge addon and start its server.

Launch Blender like this (the bridge addon must be installed first):
  blender.exe --python agent_bridge_bootstrap.py

Safe to re-run: enabling an already-enabled addon and starting a running
server are both no-ops.
"""
ADDON = "agent_blender_bridge"


def _enable_candidates():
    import bpy
    candidates = [ADDON]
    try:
        repos = bpy.context.preferences.filepaths.extension_repos
        candidates += ["bl_ext.%s.%s" % (r.module, ADDON) for r in repos]
    except Exception:
        pass
    # de-duplicate, keep order
    return list(dict.fromkeys(candidates))


def main():
    import addon_utils
    import bpy

    enabled = None
    for module in _enable_candidates():
        try:
            addon_utils.enable(module, default_set=True)
            enabled = module
            break
        except Exception as exc:
            print("[agent_bridge_bootstrap] %s not available (%s)" % (module, exc))

    if enabled is None:
        print("[agent_bridge_bootstrap] addon not installed; bridge not started")
        return

    print("[agent_bridge_bootstrap] enabled %s" % enabled)
    try:
        bpy.ops.agent_blender_bridge.server_start()
        print("[agent_bridge_bootstrap] bridge is up")
    except Exception as exc:
        print("[agent_bridge_bootstrap] start failed: %s" % exc)


main()
