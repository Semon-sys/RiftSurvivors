import bpy

from . import server


class AGENTBRIDGE_PT_status(bpy.types.Panel):
    bl_label = "Agent Bridge"
    bl_idname = "AGENTBRIDGE_PT_status"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "Agent"  # sidebar (N) tab

    @classmethod
    def poll(cls, context):
        return context.scene is not None

    def draw(self, context):
        layout = self.layout
        running = server.is_running()

        box = layout.box()
        row = box.row()
        if running:
            row.label(text="Running", icon="REC")
            row.label(text="127.0.0.1:%d" % server.get_port())
        else:
            row.label(text="Stopped", icon="X")

        col = layout.column(align=True)
        col.operator("agent_blender_bridge.server_start", icon="PLAY")
        col.operator("agent_blender_bridge.server_stop", icon="PAUSE")

        log = server.get_log(8)
        if log:
            box = layout.box()
            for line in log:
                box.label(text=line)


class AGENTBRIDGE_AP_preferences(bpy.types.AddonPreferences):
    bl_idname = __package__  # package name, never a hard-coded string

    port: bpy.props.IntProperty(
        name="Port",
        description="TCP port the bridge listens on (127.0.0.1 only)",
        default=5566, min=1024, max=65535)

    def draw(self, context):
        self.layout.prop(self, "port")
        self.layout.label(text="Connect with Tools/Blender/bridge_client.py on this port")
