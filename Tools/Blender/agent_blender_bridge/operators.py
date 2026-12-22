import bpy

from . import server

DEFAULT_PORT = 5566


def _port_from_prefs():
    entry = bpy.context.preferences.addons.get(__package__)
    if entry is not None and entry.preferences is not None:
        return int(entry.preferences.port)
    return DEFAULT_PORT


class AGENTBRIDGE_OT_server_start(bpy.types.Operator):
    """Start accepting modeling commands from the local AI agent"""
    bl_idname = "agent_blender_bridge.server_start"
    bl_label = "Start Bridge"
    bl_options = {"REGISTER"}

    @classmethod
    def poll(cls, context):
        return not server.is_running()

    def execute(self, context):
        port = _port_from_prefs()
        error = server.start(port)
        if error:
            self.report({"ERROR"}, error)
            return {"CANCELLED"}
        self.report({"INFO"}, "Agent bridge listening on 127.0.0.1:%d" % port)
        return {"FINISHED"}


class AGENTBRIDGE_OT_server_stop(bpy.types.Operator):
    """Stop accepting commands from the local AI agent"""
    bl_idname = "agent_blender_bridge.server_stop"
    bl_label = "Stop Bridge"
    bl_options = {"REGISTER"}

    @classmethod
    def poll(cls, context):
        return server.is_running()

    def execute(self, context):
        server.stop()
        self.report({"INFO"}, "Agent bridge stopped")
        return {"FINISHED"}
