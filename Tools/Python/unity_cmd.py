#!/usr/bin/env python3
"""Direct stdio MCP CLI bridge to the running Unity Editor (MCP for Unity).

Spawns `uvx --from mcpforunityserver mcp-for-unity --transport stdio`,
performs the MCP JSON-RPC 2.0 handshake, executes `tools/list` or `tools/call`,
prints JSON to stdout, and exits cleanly with a hard timeout.

Usage:
    python Tools/Python/unity_cmd.py list
    python Tools/Python/unity_cmd.py call manage_scene '{"action": "get_active"}'
    python Tools/Python/unity_cmd.py call read_console '{"action": "get", "count": "20", "types": ["error", "warning"]}'
"""

from __future__ import annotations

import argparse
import json
import os
import queue
import shutil
import subprocess
import sys
import threading
import time
from typing import Any

DEFAULT_UVX = r"C:\Users\SyiraNew\.local\bin\uvx.exe"
DEFAULT_PACKAGE = "mcpforunityserver"
DEFAULT_TIMEOUT = 25.0


def resolve_uvx(explicit: str | None) -> str:
    if explicit:
        return explicit
    if os.path.isfile(DEFAULT_UVX):
        return DEFAULT_UVX
    found = shutil.which("uvx")
    if found:
        return found
    raise FileNotFoundError(
        f"Could not find uvx at '{DEFAULT_UVX}' or on PATH."
    )


class StdioMcpClient:
    def __init__(self, uvx_path: str, package: str, timeout: float) -> None:
        self.uvx_path = uvx_path
        self.package = package
        self.timeout = timeout
        self.proc: subprocess.Popen[str] | None = None
        self._stdout_q: queue.Queue[str | None] = queue.Queue()
        self._stderr_lines: list[str] = []
        self._next_id = 1

    def __enter__(self) -> "StdioMcpClient":
        cmd = [
            self.uvx_path,
            "--from",
            self.package,
            "mcp-for-unity",
            "--transport",
            "stdio",
        ]
        self.proc = subprocess.Popen(
            cmd,
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            encoding="utf-8",
            errors="replace",
            bufsize=1,
        )
        threading.Thread(
            target=self._pump_stdout, daemon=True
        ).start()
        threading.Thread(
            target=self._pump_stderr, daemon=True
        ).start()
        self._initialize()
        return self

    def __exit__(self, exc_type: Any, exc: Any, tb: Any) -> None:
        if self.proc is None:
            return
        try:
            if self.proc.stdin:
                self.proc.stdin.close()
        except OSError:
            pass
        if self.proc.poll() is None:
            self.proc.terminate()
            try:
                self.proc.wait(timeout=2.0)
            except subprocess.TimeoutExpired:
                self.proc.kill()
                try:
                    self.proc.wait(timeout=2.0)
                except subprocess.TimeoutExpired:
                    pass

    def _pump_stdout(self) -> None:
        assert self.proc is not None and self.proc.stdout is not None
        try:
            for line in self.proc.stdout:
                self._stdout_q.put(line)
        finally:
            self._stdout_q.put(None)

    def _pump_stderr(self) -> None:
        assert self.proc is not None and self.proc.stderr is not None
        for line in self.proc.stderr:
            self._stderr_lines.append(line.rstrip("\r\n"))

    def _send(self, payload: dict[str, Any]) -> None:
        assert self.proc is not None and self.proc.stdin is not None
        raw = json.dumps(payload, separators=(",", ":")) + "\n"
        self.proc.stdin.write(raw)
        self.proc.stdin.flush()

    def _recv_for_id(self, target_id: int) -> dict[str, Any]:
        deadline = time.monotonic() + self.timeout
        while True:
            remaining = deadline - time.monotonic()
            if remaining <= 0:
                stderr_tail = "\n".join(self._stderr_lines[-20:])
                raise TimeoutError(
                    f"Timed out after {self.timeout:.1f}s waiting for MCP response id={target_id}."
                    + (f"\nstderr:\n{stderr_tail}" if stderr_tail else "")
                )
            try:
                line = self._stdout_q.get(timeout=remaining)
            except queue.Empty:
                stderr_tail = "\n".join(self._stderr_lines[-20:])
                raise TimeoutError(
                    f"Timed out after {self.timeout:.1f}s waiting for MCP response id={target_id}."
                    + (f"\nstderr:\n{stderr_tail}" if stderr_tail else "")
                )
            if line is None:
                rc = self.proc.poll() if self.proc else None
                stderr_tail = "\n".join(self._stderr_lines[-20:])
                raise RuntimeError(
                    f"MCP server closed stdout unexpectedly (exit={rc})."
                    + (f"\nstderr:\n{stderr_tail}" if stderr_tail else "")
                )
            line = line.strip()
            if not line:
                continue
            try:
                msg = json.loads(line)
            except json.JSONDecodeError:
                continue
            if isinstance(msg, dict) and msg.get("id") == target_id:
                return msg

    def request(self, method: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
        req_id = self._next_id
        self._next_id += 1
        payload: dict[str, Any] = {
            "jsonrpc": "2.0",
            "id": req_id,
            "method": method,
        }
        if params is not None:
            payload["params"] = params
        self._send(payload)
        return self._recv_for_id(req_id)

    def notify(self, method: str, params: dict[str, Any] | None = None) -> None:
        payload: dict[str, Any] = {
            "jsonrpc": "2.0",
            "method": method,
        }
        if params is not None:
            payload["params"] = params
        self._send(payload)

    def _initialize(self) -> None:
        resp = self.request(
            "initialize",
            {
                "protocolVersion": "2024-11-05",
                "capabilities": {},
                "clientInfo": {"name": "unity_cmd", "version": "1.0.0"},
            },
        )
        if "error" in resp:
            raise RuntimeError(f"MCP initialize failed: {resp['error']}")
        self.notify("notifications/initialized", {})


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="CLI wrapper for MCP for Unity (stdio transport)."
    )
    parser.add_argument(
        "--uvx",
        default=None,
        help=f"Path to uvx executable (default: {DEFAULT_UVX}).",
    )
    parser.add_argument(
        "--package",
        default=DEFAULT_PACKAGE,
        help=f"Python package name for uvx --from (default: {DEFAULT_PACKAGE}).",
    )
    parser.add_argument(
        "--timeout",
        type=float,
        default=DEFAULT_TIMEOUT,
        help=f"Hard timeout in seconds per RPC call (default: {DEFAULT_TIMEOUT}).",
    )

    sub = parser.add_subparsers(dest="command", required=True)

    list_p = sub.add_parser("list", help="List available Unity MCP tools and schemas.")
    list_p.add_argument(
        "--names-only",
        action="store_true",
        help="Print only tool names instead of full schemas.",
    )

    call_p = sub.add_parser("call", help="Invoke a Unity MCP tool.")
    call_p.add_argument("tool_name", help="Exact Unity MCP tool name.")
    call_p.add_argument(
        "json_args",
        nargs="?",
        default="{}",
        help="JSON object string of arguments for the tool (default: '{}').",
    )

    return parser.parse_args(argv)


def main(argv: list[str]) -> int:
    args = parse_args(argv)
    try:
        uvx_path = resolve_uvx(args.uvx)
    except FileNotFoundError as exc:
        print(json.dumps({"error": str(exc)}), file=sys.stderr)
        return 2

    if args.command == "call":
        try:
            tool_args = json.loads(args.json_args)
            if not isinstance(tool_args, dict):
                raise ValueError("json_args must decode to a JSON object.")
        except Exception as exc:
            print(
                json.dumps({"error": f"Invalid json_args: {exc}"}),
                file=sys.stderr,
            )
            return 2
    else:
        tool_args = {}

    try:
        with StdioMcpClient(uvx_path, args.package, args.timeout) as client:
            if args.command == "list":
                resp = client.request("tools/list", {})
                if "error" in resp:
                    print(json.dumps(resp, indent=2))
                    return 1
                tools = resp.get("result", {}).get("tools", [])
                if args.names_only:
                    print(json.dumps([t.get("name") for t in tools], indent=2))
                else:
                    print(json.dumps(tools, indent=2))
                return 0

            resp = client.request(
                "tools/call",
                {"name": args.tool_name, "arguments": tool_args},
            )
            if "error" in resp:
                print(json.dumps(resp, indent=2))
                return 1
            result = resp.get("result", {})
            print(json.dumps(result, indent=2))
            return 1 if result.get("isError") else 0
    except Exception as exc:
        print(json.dumps({"error": str(exc)}), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
