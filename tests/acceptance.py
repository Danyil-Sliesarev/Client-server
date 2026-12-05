
"""Final acceptance checks including GitHub OAuth against a local provider fixture."""
import base64
import contextlib
from concurrent.futures import ThreadPoolExecutor
import datetime as dt
import hashlib
from http.cookies import SimpleCookie
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import sqlite3
import ssl
import threading
import time
from urllib.error import HTTPError
from urllib.parse import parse_qs, urlencode, urlsplit
from urllib.request import build_opener, HTTPSHandler, HTTPRedirectHandler, Request, urlopen
from integration import call, photo_form, server

class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None

def browser_request(base, path, status, cookies, method="GET", headers=None):
    request = Request(base + path, method=method, headers={
        "Cookie": "; ".join(name + "=" + value for name,value in cookies.items()), **(headers or {})
    })
    try:
        response = build_opener(NoRedirect(), HTTPSHandler(context=ssl._create_unverified_context())).open(request, timeout=10)
    except HTTPError as error:
        response = error
    with response:
        payload = response.read()
        assert response.status == status, (path, status, response.status, payload)
        for header in response.headers.get_all("Set-Cookie", []):
            parsed = SimpleCookie(header)
            for name, value in parsed.items():
                assert value["secure"] and value["httponly"], header
                if value.value:
                    cookies[name] = value.value
                else:
                    cookies.pop(name, None)
        mime = response.headers.get("Content-Type","")
        return response.headers, json.loads(payload) if "json" in mime and payload else payload

@contextlib.contextmanager
def provider():
    class Provider(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def send_json(self, status, body):
            data = json.dumps(body).encode()
            self.send_response(status)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)

        def do_GET(self):
            path = urlsplit(self.path)
            if path.path == "/user" and self.headers.get("Authorization") == "Bearer fixture-access-token":
                self.send_json(200, {"id":4321, "login":"oauth-fixture"})
            elif path.path == "/v2/rates":
                quote = parse_qs(path.query)["quotes"][0]
                self.server.rate_requests.append(quote)
                if quote == "USD":
                    self.send_json(200, [{"date":"2026-12-04","base":"EUR","quote":"USD","rate":1.17}])
                else:
                    self.send_json(503, {})
            else:
                self.send_json(404, {})

        def do_POST(self):
            data = parse_qs(self.rfile.read(int(self.headers["Content-Length"])).decode())
            verifier = data.get("code_verifier", [""])[0]
            challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).decode().rstrip("=")
            if (self.path == "/token" and data.get("code") == ["fixture-code"] and
                self.server.challenge == challenge and data.get("client_secret") == ["fixture-only-secret"]):
                self.send_json(200, {"access_token":"fixture-access-token","token_type":"bearer"})
            else:
                self.send_json(400, {"error":"invalid_grant"})

    with ThreadingHTTPServer(("127.0.0.1",0), Provider) as fixture:
        fixture.challenge = None
        fixture.rate_requests = []
        worker = threading.Thread(target=fixture.serve_forever, daemon=True)
        worker.start()
        try:
            yield f"http://127.0.0.1:{fixture.server_port}", fixture
        finally:
            fixture.shutdown()
            worker.join()

def oauth(base, fixture):
    client = {}
    headers,_ = browser_request(base,"/api/auth/github",302,client)
    query = parse_qs(urlsplit(headers["Location"]).query)
    assert query["code_challenge_method"] == ["S256"] and len(query["state"][0]) > 25
    fixture.challenge = query["code_challenge"][0]
    callback = "/signin-github?" + urlencode({"state":query["state"][0], "code":"fixture-code"})
    headers,_ = browser_request(base,callback,302,client)
    assert headers["Location"] == "/?oauth=complete"
    browser_request(base,"/api/auth/github/complete",400,client,method="POST")
    _,csrf = browser_request(base,"/api/auth/github/csrf",200,client)
    _,tokens = browser_request(base,"/api/auth/github/complete",200,client,method="POST",
        headers={"X-CSRF-Token":csrf["token"]})
    assert tokens["user"]["role"] == "client" and tokens["user"]["name"] == "oauth-fixture"
    browser_request(base,"/api/auth/github/complete",401,client,method="POST")
    assert call(base,"GET","/api/auth/me",200,token=tokens["accessToken"])["id"] == tokens["user"]["id"]

def full(base,db,fixture):
    html = call(base,"GET","/",200)
    assert b'/app.js' in html and b'/styles.css' in html
    assert b'function loadCatalog' in call(base,"GET","/app.js",200)
    with urlopen(base) as page:
        assert "frame-ancestors 'none'" in page.headers["Content-Security-Policy"]
    usd = call(base,"GET","/api/rates/USD",200)
    assert usd["rate"] == 1.17 and call(base,"GET","/api/rates/USD",200) == usd
    assert fixture.rate_requests.count("USD") == 1
    call(base,"GET","/api/rates/PLN",503)

    login = lambda email, pwd: call(base,"POST","/api/auth/login",200,{"email":email,"password":pwd})
    admin = login("admin@example.test","testing-only-secret-password")["accessToken"]
    manager = login("manager@example.test","testing-manager-long-password")["accessToken"]
    account = {"email":"full-client@example.test","name":"Full client","password":"testing-client-long-password"}
    call(base,"POST","/api/auth/register",400,account | {"role":"admin"})
    client_id = call(base,"POST","/api/auth/register",201,account)["id"]
    client = login(account["email"],account["password"])["accessToken"]
    resource = {"name":"Fixture room","type":"room","description":"Reserved for testing","hourlyPriceCents":1900}
    foreign = call(base,"POST","/api/resources",201,resource,token=admin)
    foreign_path = "/api/resources/" + str(foreign["id"])
    call(base,"PUT",foreign_path,403,resource,token=manager)
    value = call(base,"POST","/api/resources",201,resource | {"name":"Owned room"},token=manager)
    path = "/api/resources/" + str(value["id"])
    fake,mime = photo_form(b"not an image, at all")
    call(base,"POST",path+"/photo",400,fake,token=manager,content=mime)
    call(base,"POST",path+"/reviews",403,{"rating":5,"text":"Позитивний відгук"},token=client)

    start = dt.datetime.now(dt.timezone.utc)+dt.timedelta(days=1)
    end = start+dt.timedelta(hours=1)
    slot = {"resourceId":value["id"],"startsAt":start.isoformat(),"endsAt":end.isoformat()}
    with urlopen(base+path+"/events",timeout=8) as events:
        assert events.readline() == b"event: availability\n"
        assert events.readline() == b"data: {}\n"
        assert events.readline() == b"\n"
        with ThreadPoolExecutor(max_workers=2) as pool:
            checked = list(pool.map(lambda _: call(base,"POST","/api/bookings",(201,409),slot,token=client), range(2)))
        assert sum("id" in result for result in checked) == 1
        assert sum(result.get("status")==409 for result in checked) == 1
        assert events.readline() == b"event: availability\n"
    reservation = next(result for result in checked if "id" in result)
    route = "/api/bookings/" + str(reservation["id"])
    call(base,"POST",route+"/confirm",200,token=manager)
    for _ in range(30):
        if call(base,"GET","/api/notices",200,token=client):
            break
        time.sleep(.15)
    else:
        raise AssertionError("Notice was not processed")
    assert call(base,"GET",path+"/availability?day="+start.date().isoformat(),200)["occupied"]
    with contextlib.closing(sqlite3.connect(db)) as sql:
        row=sql.execute("SELECT Status, ClientId FROM Reservations WHERE Id=?", (reservation["id"],)).fetchone()
        assert row == ("confirmed",client_id)
        stored=sql.execute("SELECT PasswordHash FROM Accounts WHERE Id=?", (client_id,)).fetchone()[0]
        assert stored and stored != account["password"]
    adjacent = slot | {"startsAt":end.isoformat(),"endsAt":(end+dt.timedelta(hours=1)).isoformat()}
    other = call(base,"POST","/api/bookings",201,adjacent,token=client)
    call(base,"DELETE","/api/bookings/"+str(other["id"]),204,token=client)
    call(base,"GET","/api/admin/users",403,token=manager)
    call(base,"PUT",f"/api/admin/users/{client_id}/role",200,{"role":"manager"},token=admin)
    call(base,"GET","/api/auth/me",401,token=client)
    assert call(base,"GET","/swagger/v1/swagger.json",200)["components"]["securitySchemes"]["Bearer"]["scheme"] == "bearer"

if __name__ == "__main__":
    with provider() as (provider_url, fixture):
        env = {
            "GitHub__ClientId":"fixture-only-client", "GitHub__ClientSecret":"fixture-only-secret",
            "GitHub__DevelopmentBaseUrl":provider_url, "Currency__BaseUrl":provider_url+"/v2/",
            "Bootstrap__ManagerEmail":"manager@example.test",
            "Bootstrap__ManagerPassword":"testing-manager-long-password",
            "Cors__Origins__0":"http://localhost:3000",
        }
        with server(env) as (base,db):
            full(base,db,fixture)
            with urlopen(Request(base+"/api/bookings",method="OPTIONS",headers={
                "Origin":"http://localhost:3000","Access-Control-Request-Method":"POST",
                "Access-Control-Request-Headers":"authorization,content-type"
            })) as response:
                assert response.headers["Access-Control-Allow-Origin"] == "http://localhost:3000"
            with urlopen(Request(base+"/api/resources",headers={"Origin":"http://untrusted.example.test"})) as response:
                assert response.headers.get("Access-Control-Allow-Origin") is None
        with server(env, tls=True) as (base,_):
            oauth(base,fixture)
    print("Acceptance checks passed: UI, OAuth with PKCE and CSRF, CORS, ownership, race, SSE, background notices and rates.")
