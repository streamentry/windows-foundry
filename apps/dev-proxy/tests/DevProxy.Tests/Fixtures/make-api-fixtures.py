"""Synthetic API fixtures for API Regression Capsule.

Writes <out>/pairs/NNN-before.json, NNN-after.json and labels.tsv (id, material 0/1, kind) for 100 response pairs,
and <out>/hars/NNN.har plus seeds.tsv for 20 HAR files with planted secrets in headers, cookies, query and body.
Every pair carries a planted token in its body. Usage: python -I make-api-fixtures.py <out> [seed]
"""
import base64, copy, json, os, random, sys

out = sys.argv[1]; rng = random.Random(int(sys.argv[2]) if len(sys.argv) > 2 else 16)
os.makedirs(os.path.join(out, "pairs"), exist_ok=True); os.makedirs(os.path.join(out, "hars"), exist_ok=True)

def secret(prefix): return prefix + "".join(rng.choice("abcdefghjkmnpqrstuvwxyz23456789") for _ in range(16))

def item(i, coupon):
    it = {"id": 1000 + i, "sku": f"SKU-{rng.randint(100, 999)}", "price": round(rng.uniform(1, 90), 2), "inStock": rng.random() > .3,
          "tags": [rng.choice(["new", "sale", "eco"])], "seller": {"id": rng.randint(1, 50), "name": rng.choice(["Ann", "Bo", "Cy"])}}
    if coupon: it["coupon"] = rng.choice(["SPRING", "VIP"])          # optional: only on some items
    return it

def response(n):
    items = [item(i, i % 2 == 0) for i in range(n)]
    if n == 1: items.append(item(1, False))                            # keep coupon optional in every baseline
    return {"page": 1, "next": f"/orders?page=2", "total": rng.randint(10, 500), "items": items,
            "session": {"access_token": secret("tok-"), "expires": 3600}}

def values_changed(a):
    b = copy.deepcopy(a); b["total"] += 1; b["next"] = "/orders?page=3"
    for it in b["items"]: it["price"] = round(it["price"] + 1, 2); it["seller"]["name"] = "Dee"; it["inStock"] = not it["inStock"]
    b["session"]["access_token"] = secret("tok-"); return b
def paginated(a):
    b = values_changed(a); b["items"] = b["items"][:1] + [item(9, False) for _ in range(rng.randint(2, 5))]; return b
def reordered(a):
    b = values_changed(a); b = dict(reversed(list(b.items()))); b["items"] = [dict(reversed(list(i.items()))) for i in b["items"]]; return b
def optional_absent(a):
    b = values_changed(a); [i.pop("coupon", None) for i in b["items"]]; return b
def field_added(a):
    b = values_changed(a); [i.update({"rating": {"stars": 4, "count": 9}}) for i in b["items"]]; b["currency"] = "EUR"; return b

def removed_required(a):
    b = values_changed(a); key = rng.choice(["sku", "price", "tags", "seller"]); [i.pop(key) for i in b["items"]]; return b
def removed_top(a):
    b = values_changed(a); b.pop(rng.choice(["total", "next", "page"])); return b
def id_to_string(a):
    b = values_changed(a); [i.update({"id": str(i["id"])}) for i in b["items"]]; return b
def price_to_string(a):
    b = values_changed(a); [i.update({"price": f"{i['price']:.2f}"}) for i in b["items"]]; return b
def now_null(a):
    b = values_changed(a); b["items"][0]["seller"] = None; return b
def missing_some(a):
    b = values_changed(a); b["items"].append(item(7, False)); b["items"][-1].pop("price"); return b
def nested_removed(a):
    b = values_changed(a); [i["seller"].pop("name") for i in b["items"]]; return b
def bool_to_string(a):
    b = values_changed(a); [i.update({"inStock": "yes" if i["inStock"] else "no"}) for i in b["items"]]; return b
def items_to_object(a):
    b = values_changed(a); b["items"] = {"data": b["items"]}; return b
def tags_to_string(a):
    b = values_changed(a); [i.update({"tags": ",".join(i["tags"])}) for i in b["items"]]; return b

safe = [values_changed, paginated, reordered, optional_absent, field_added]
material = [removed_required, removed_top, id_to_string, price_to_string, now_null, missing_some, nested_removed, bool_to_string, items_to_object, tags_to_string]
labels = []
for n in range(100):
    a = response(rng.randint(1, 4))
    f = safe[n % 5] if n % 2 == 0 else material[(n // 2) % 10]
    b = f(a)
    for name, doc in (("before", a), ("after", b)):
        with open(os.path.join(out, "pairs", f"{n:03}-{name}.json"), "w", encoding="utf-8", newline="\n") as fh: json.dump(doc, fh, indent=2)
    labels.append(f"{n:03}\t{0 if f in safe else 1}\t{f.__name__}")
open(os.path.join(out, "pairs", "labels.tsv"), "w", encoding="utf-8", newline="\n").write("\n".join(labels) + "\n")

seeds = []
for n in range(20):
    s = {k: secret(k + "-") for k in ("bearer", "cookie", "setcookie", "apikey", "refresh", "password", "apiheader")}
    s["email"] = f"user{n}.{secret('')[:6]}@example.test"
    s["jwt"] = "eyJhbGciOiJIUzI1NiJ9." + base64.urlsafe_b64encode(secret("sub").encode()).decode().rstrip("=") + "." + secret("")
    body = response(2); body["session"]["access_token"] = s["jwt"]; body["session"]["refresh_token"] = s["refresh"]
    body["account"] = {"email": s["email"], "password": s["password"], "displayName": "Test User"}
    text = json.dumps(body)
    content = {"mimeType": "application/json; charset=utf-8", "text": text}
    if n % 2: content = {"mimeType": "application/json", "encoding": "base64", "text": base64.b64encode(text.encode()).decode()}
    har = {"log": {"version": "1.2", "creator": {"name": "synthetic", "version": "1"}, "entries": [
        {"request": {"method": "GET", "url": "https://cdn.example.test/logo.png", "headers": []}, "response": {"status": 200, "headers": [], "content": {"mimeType": "image/png", "text": "AAAA"}}},
        {"request": {"method": "GET", "url": f"https://api.example.test/v2/orders?api_key={s['apikey']}&page=1",
                     "headers": [{"name": "Authorization", "value": "Bearer " + s["bearer"]}, {"name": "X-Api-Key", "value": s["apiheader"]}, {"name": "Host", "value": "api.example.test"}],
                     "cookies": [{"name": "sid", "value": s["cookie"]}], "queryString": [{"name": "api_key", "value": s["apikey"]}, {"name": "page", "value": "1"}]},
         "response": {"status": 200, "headers": [{"name": "Set-Cookie", "value": "sid=" + s["setcookie"] + "; HttpOnly"}, {"name": "Content-Type", "value": "application/json"}], "content": content}}]}}
    with open(os.path.join(out, "hars", f"{n:03}.har"), "w", encoding="utf-8", newline="\n") as fh: json.dump(har, fh, indent=1)
    seeds += [f"{n:03}\t{k}\t{v}" for k, v in s.items()]
open(os.path.join(out, "hars", "seeds.tsv"), "w", encoding="utf-8", newline="\n").write("\n".join(seeds) + "\n")
print(f"wrote 100 pairs ({sum(l.split(chr(9))[1] == '1' for l in labels)} material) and 20 HAR files ({len(seeds)} planted secrets)")
