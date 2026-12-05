"""HTTP integration tests against a temporary SQLite database."""
import base64
import contextlib
import datetime as dt
import json
import os
from pathlib import Path
import socket
import ssl
import sqlite3
import subprocess
import tempfile
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]
PNG = base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==")

def free_port():
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        return sock.getsockname()[1]

def call(base, method, route, expected, body=None, token=None, content="application/json", headers=None):
    request_headers = {"Content-Type": content, **(headers or {})}
    if token:
        request_headers["Authorization"] = "Bearer " + token
    data = json.dumps(body).encode() if body is not None and not isinstance(body, bytes) else body
    req = Request(base + route, data=data, method=method, headers=request_headers)
    try:
        response = urlopen(req, timeout=15, context=ssl._create_unverified_context() if base.startswith("https://127.0.0.1:") else None)
    except HTTPError as error:
        response = error
    with response:
        payload = response.read()
        assert response.status in (expected if isinstance(expected, tuple) else (expected,)), (method, route, expected, response.status, payload)
        mime = response.headers.get("Content-Type", "")
        return json.loads(payload) if "json" in mime and payload else payload

@contextlib.contextmanager
def server(extra_env=None, tls=False):
    with tempfile.TemporaryDirectory(prefix="booking-test-") as work:
        db = Path(work) / "test.db"
        scheme = "https" if tls else "http"
        base = f"{scheme}://127.0.0.1:{free_port()}"
        env = os.environ | {
            "ASPNETCORE_ENVIRONMENT": "Development",
            "ASPNETCORE_URLS": base,
            "Auth__SigningKey": base64.b64encode(os.urandom(48)).decode(),
            "Bootstrap__AdminEmail": "admin@example.test",
            "Bootstrap__AdminPassword": "testing-only-secret-password",
            "ConnectionStrings__Booking": f"Data Source={db}",
            "Storage__Path": str(Path(work) / "photos"),
            "Storage__AzureContainer": "",
        }
        env.update(extra_env or {})
        log = Path(work) / "server.log"
        with log.open("wb") as stream:
            proc = subprocess.Popen(
                ["dotnet", str(ROOT / "bin/Debug/net10.0/Booking.dll")],
                cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT,
            )
            try:
                for _ in range(120):
                    if proc.poll() is not None:
                        raise RuntimeError(log.read_text(encoding="utf-8", errors="replace"))
                    try:
                        call(base, "GET", "/health", 200)
                        break
                    except URLError:
                        time.sleep(.1)
                else:
                    raise RuntimeError("Server startup timed out")
                yield base, db
            finally:
                proc.terminate()
                proc.wait(timeout=10)

def photo_form(content=PNG, mime="image/png"):
    boundary = "BookingBoundary"
    prefix = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"photo.png\"\r\n"
              f"Content-Type: {mime}\r\n\r\n").encode()
    return prefix + content + f"\r\n--{boundary}--\r\n".encode(), f"multipart/form-data; boundary={boundary}"

def exercise(base, db):
    call(base,"GET","/api/bookings",401)
    credentials = {"email":"admin@example.test","password":"testing-only-secret-password"}
    session = call(base,"POST","/api/auth/login",200,credentials)
    token = session["accessToken"]
    resource = {"name":"North room","type":"room","description":"Meeting room","hourlyPriceCents":1200}
    bad = call(base,"POST","/api/resources",400,resource | {"hourlyPriceCents":-1},token=token)
    assert "errors" in bad
    value = call(base,"POST","/api/resources",201,resource,token=token)
    resource_id = value["id"]
    route = f"/api/resources/{resource_id}"
    assert call(base,"GET","/api/resources?type=room&pageSize=1",200)["total"] == 1
    assert call(base,"PUT",route,200,resource | {"name":"Updated room"},token=token)["name"] == "Updated room"
    form,mime = photo_form()
    call(base,"POST",route+"/photo",200,form,token=token,content=mime)
    assert call(base,"GET",route+"/photo",200) == PNG
    assert "/api/bookings" in call(base,"GET","/swagger/v1/swagger.json",200)["paths"]
    start = dt.datetime.now(dt.timezone.utc) + dt.timedelta(days=1)
    booking = {"resourceId":resource_id,"startsAt":start.isoformat(),"endsAt":(start+dt.timedelta(hours=1)).isoformat()}
    client_input = {"email":"client@example.test","password":"testing-client-long-password"}
    call(base,"POST","/api/auth/register",201,client_input | {"name":"Booking client"})
    member = call(base,"POST","/api/auth/login",200,client_input)["accessToken"]
    call(base,"POST","/api/resources",403,resource,token=member)
    reservation = call(base,"POST","/api/bookings",201,booking,token=member)
    assert reservation["resource"]["id"] == resource_id
    call(base,"POST","/api/bookings",409,booking,token=member)
    booking_route = f"/api/bookings/{reservation['id']}"
    call(base,"POST",booking_route+"/confirm",403,token=member)
    call(base,"POST",booking_route+"/confirm",200,token=token)
    with contextlib.closing(sqlite3.connect(db)) as connection:
        assert connection.execute("SELECT Status FROM Reservations WHERE Id=?", (reservation["id"],)).fetchone() == ("confirmed",)
    call(base,"DELETE",booking_route,204,token=token)
    call(base,"DELETE",route,409,token=token)
    rotated = call(base,"POST","/api/auth/refresh",200,{"refreshToken":session["refreshToken"]})
    call(base,"POST","/api/auth/refresh",401,{"refreshToken":session["refreshToken"]})
    call(base,"POST","/api/auth/logout",204,token=rotated["accessToken"])
    call(base,"GET","/api/auth/me",401,token=token)
    call(base,"POST","/api/auth/refresh",401,{"refreshToken":rotated["refreshToken"]})

if __name__ == "__main__":
    with server() as (base, db):
        exercise(base, db)
    print("HTTP integration checks passed")
