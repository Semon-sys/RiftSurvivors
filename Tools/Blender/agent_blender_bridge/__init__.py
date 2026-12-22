"""Agent Blender Bridge - lets the local AI agent execute Python in a live Blender session.

The addon serves newline-delimited JSON requests on 127.0.0.1 (default port 5566).
Requests are queued and executed on Blender's main thread by a timer pump, so bpy
access is thread-safe and the UI keeps refreshing between commands.

Protocol:
    request:  {"id": "...", "op": "ping"|"exec"|"eval", "code": "..."}
    response: {"id": "...", "ok": true, "result": ..., "stdout": "..."}
              {"id": "...", "ok": false, "error": "...", "traceback": "...", "stdout": "..."}

Security: localhost only by design - the bridge runs arbitrary Python from any
local process that connects. Start/stop it from the View3D "Agent" sidebar tab.
"""
import bpy

from . import operators, server, ui

classes = (
    operators.AGENTBRIDGE_OT_server_start,
    operators.AGENTBRIDGE_OT_server_stop,
    ui.AGENTBRIDGE_PT_status,
    ui.AGENTBRIDGE_AP_preferences,
)


def register():
    # Registration stays free of scene edits, file writes and network access;
    # the server only starts when the operator is invoked (panel button or bootstrap).
    registered = []
    try:
        for cls in classes:
            bpy.utils.register_class(cls)
            registered.append(cls)
    except Exception:
        for cls in reversed(registered):
            bpy.utils.unregister_class(cls)
        raise


def unregister():
    # Reverse every registration; stop the server and its timer before the types go.
    server.stop()
    for cls in reversed(classes):
        bpy.utils.unregister_class(cls)
