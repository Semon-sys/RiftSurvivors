#!/usr/bin/env python3
"""Client for the Agent Blender Bridge addon (Tools/Blender/agent_blender_bridge).

Talks newline-delimited JSON to a live Blender session on 127.0.0.1 and prints
the JSON response. Stdlib only - run with any Python 3.9+.

Examples:
  python bridge_client.py ping
  python bridge_client.py eval "len(bpy.data.objects)"
  python bridge_client.py exec "import bpy; bpy.ops.mesh.primitive_cube_add()"
  python bridge_client.py exec --file my_model_script.py
"""
import argparse
import json
import socket
import sys

DEFAULT_HOST = "127.0.0.1"
DEFAULT_PORT = 5566


def call(host, port, op, code="", timeout=600.0, msg_id="1"):
    payload = {"id": msg_id, "op": op, "code": code}
    with socket.create_connection((host, port), timeout=15) as sock:
        sock.sendall((json.dumps(payload) + "\n").encode("utf-8"))
        sock.settimeout(timeout)
        buf = b""
        while b"\n" not in buf:
            chunk = sock.recv(65536)
            if not chunk:
                raise ConnectionError("bridge closed the connection before replying")
            buf += chunk
        line = buf.partition(b"\n")[0]
    return json.loads(line.decode("utf-8"))


def main():
    ap = argparse.ArgumentParser(description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("op", choices=["ping", "exec", "eval"])
    ap.add_argument("code", nargs="?", default="")
    ap.add_argument("--file", help="read code from this file instead of the code argument")
    ap.add_argument("--host", default=DEFAULT_HOST)
    ap.add_argument("--port", type=int, default=DEFAULT_PORT)
    ap.add_argument("--timeout", type=float, default=600.0,
                    help="seconds to wait for the reply (renders take a while)")
    ap.add_argument("--quiet", action="store_true",
                    help="print only the result value / stdout, not the whole JSON")
    args = ap.parse_args()

    code = args.code
    if args.file:
        with open(args.file, "r", encoding="utf-8") as handle:
            code = handle.read()

    try:
        resp = call(args.host, args.port, args.op, code, args.timeout)
    except (ConnectionRefusedError, ConnectionError, OSError) as exc:
        print("bridge not reachable at %s:%d - %s" % (args.host, args.port, exc), file=sys.stderr)
        print("start it in Blender: View3D > N panel > Agent tab > Start Bridge", file=sys.stderr)
        return 2

    if args.quiet:
        if resp.get("ok"):
            if resp.get("result") is not None:
                print(resp["result"])
            if resp.get("stdout"):
                print(resp["stdout"], end="" if resp["stdout"].endswith("\n") else "\n")
        else:
            print(resp.get("error"), file=sys.stderr)
            print(resp.get("traceback", ""), file=sys.stderr)
    else:
        print(json.dumps(resp, indent=2))

    return 0 if resp.get("ok") else 1


if __name__ == "__main__":
    sys.exit(main())
