"""TCP bridge server core: socket handling, queueing and main-thread execution."""
from __future__ import annotations

import bpy
import contextlib
import io
import json
import queue
import socket
import socketserver
import threading
import time
import traceback
import uuid

MAX_LINE = 10 * 1024 * 1024   # hard cap for one request line
MAX_STDOUT = 8000             # cap for stdout returned to the caller
PUMP_INTERVAL = 0.05          # seconds between queue drains
MAX_PER_TICK = 4              # requests executed per timer tick

# Persistent namespace shared by all exec/eval calls, so an agent session can
# build state incrementally ("bpy" imported once, referenced again later).
SESSION = {"__name__": "agent_bridge_session"}

_log_lines = []
_requests = queue.Queue()
_conns = {}
_conns_lock = threading.Lock()
_state_lock = threading.Lock()
_server = None
_running = False
_port = 0


def log(text):
    _log_lines.append("[%s] %s" % (time.strftime("%H:%M:%S"), text))
    del _log_lines[:-200]
    print("[agent_blender_bridge] %s" % text)


def get_log(limit=12):
    return _log_lines[-limit:]


def is_running():
    return _running


def get_port():
    return _port


def _jsonable(value):
    try:
        return json.loads(json.dumps(value, default=repr))
    except (TypeError, ValueError):
        return repr(value)


class _Handler(socketserver.StreamRequestHandler):
    """Reads newline-delimited JSON requests and forwards them to the queue."""

    def setup(self):
        super().setup()
        self.conn_id = uuid.uuid4().hex
        with _conns_lock:
            _conns[self.conn_id] = self.request
        log("client connected (%d open)" % len(_conns))

    def handle(self):
        while True:
            try:
                line = self.rfile.readline(MAX_LINE)
            except (OSError, socket.timeout):
                return
            if not line:
                return
            if not line.endswith(b"\n"):
                self._reply({"id": None, "ok": False,
                             "error": "request exceeds %d bytes" % MAX_LINE})
                return
            try:
                req = json.loads(line)
                if not isinstance(req, dict):
                    raise ValueError("request must be a JSON object")
            except ValueError as exc:
                self._reply({"id": None, "ok": False, "error": "bad request: %s" % exc})
                continue
            _requests.put((self.conn_id, req))

    def finish(self):
        with _conns_lock:
            _conns.pop(self.conn_id, None)
        try:
            super().finish()
        except OSError:
            pass
        log("client disconnected (%d open)" % len(_conns))

    def _reply(self, resp):
        try:
            self.request.sendall((json.dumps(resp) + "\n").encode("utf-8"))
        except OSError:
            pass


def _execute(req):
    rid = req.get("id")
    op = req.get("op", "exec")
    code = req.get("code", "")
    resp = {"id": rid, "op": op, "ok": False}
    buf = io.StringIO()
    try:
        with contextlib.redirect_stdout(buf), contextlib.redirect_stderr(buf):
            if op == "ping":
                ctx = bpy.context
                resp["result"] = {
                    "blender": bpy.app.version_string,
                    "scene": ctx.scene.name if ctx.scene else None,
                    "mode": ctx.mode,
                    "objects": len(bpy.data.objects),
                }
                resp["ok"] = True
            elif not isinstance(code, str):
                raise ValueError("code must be a string")
            elif op == "eval":
                value = eval(code, SESSION)  # deliberate: this is the addon's purpose
                resp["result"] = _jsonable(value)
                resp["ok"] = True
            elif op == "exec":
                exec(code, SESSION)          # deliberate: this is the addon's purpose
                resp["ok"] = True
            else:
                raise ValueError("unknown op: %r" % (op,))
    except Exception as exc:
        resp["error"] = "%s: %s" % (type(exc).__name__, exc)
        resp["traceback"] = traceback.format_exc()
    text = buf.getvalue()
    if len(text) > MAX_STDOUT:
        text = "..." + text[-MAX_STDOUT:]
    resp["stdout"] = text
    return resp


def _pump():
    """Drain queued requests on Blender's main thread, then reply to each client."""
    if not _running:
        return None  # removes the timer
    for _ in range(MAX_PER_TICK):
        try:
            conn_id, req = _requests.get_nowait()
        except queue.Empty:
            break
        resp = _execute(req)
        with _conns_lock:
            sock = _conns.get(conn_id)
        if sock is None:
            log("reply skipped: client gone")
            continue
        try:
            sock.sendall((json.dumps(resp) + "\n").encode("utf-8"))
        except OSError as exc:
            log("reply failed: %s" % exc)
    return PUMP_INTERVAL


def start(port):
    """Start the bridge. Returns None on success, otherwise an error message."""
    global _server, _running, _port
    with _state_lock:
        if _running:
            return None  # already running; idempotent success

        class _Server(socketserver.ThreadingTCPServer):
            allow_reuse_address = True
            daemon_threads = True

        try:
            srv = _Server(("127.0.0.1", port), _Handler)
        except OSError as exc:
            return "cannot bind 127.0.0.1:%d - %s" % (port, exc)
        _server = srv
        _port = port
        thread = threading.Thread(target=srv.serve_forever, name="agent_blender_bridge",
                                  daemon=True)
        thread.start()
        _running = True
        # persistent=True keeps the pump across file loads and new scenes.
        bpy.app.timers.register(_pump, first_interval=PUMP_INTERVAL, persistent=True)
        log("listening on 127.0.0.1:%d" % port)
        return None


def stop():
    """Stop the bridge and close all connections. Safe to call twice."""
    global _server, _running, _port
    with _state_lock:
        if not _running:
            return
        _running = False
        srv = _server
        _server = None
    try:
        bpy.app.timers.unregister(_pump)
    except ValueError:
        pass  # already removed
    if srv is not None:
        try:
            srv.shutdown()
            srv.server_close()
        except OSError as exc:
            log("shutdown error: %s" % exc)
    with _conns_lock:
        conns = list(_conns.values())
        _conns.clear()
    for sock in conns:
        try:
            sock.close()
        except OSError:
            pass
    log("stopped")
