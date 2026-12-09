import http.server
import os
import socketserver

os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), "out"))


class Handler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {
        **http.server.SimpleHTTPRequestHandler.extensions_map,
        ".wasm": "application/wasm",
        ".js": "text/javascript",
        ".mjs": "text/javascript",
    }


with socketserver.TCPServer(("127.0.0.1", 8123), Handler) as httpd:
    print("serving out/ on http://127.0.0.1:8123", flush=True)
    httpd.serve_forever()
