import http.server
import os
import socketserver

here = os.path.dirname(os.path.abspath(__file__))
root = os.environ.get("ROOT") or os.path.join(here, "out")
port = int(os.environ.get("PORT") or "8123")

os.chdir(root)


class Handler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {
        **http.server.SimpleHTTPRequestHandler.extensions_map,
        ".wasm": "application/wasm",
        ".js": "text/javascript",
        ".mjs": "text/javascript",
        ".d.mts": "text/javascript",
    }


with socketserver.TCPServer(("127.0.0.1", port), Handler) as httpd:
    print(f"serving {root} on http://127.0.0.1:{port}", flush=True)
    httpd.serve_forever()
