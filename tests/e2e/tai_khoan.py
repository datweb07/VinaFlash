"""Chuẩn bị tài khoản và dữ liệu thử trên API, database Docker ở máy."""
from vf import account, api, sql


def coins(acc, coin, gem=0):
    api("GET", "/api/wallet", token=acc["token"])  # tạo ví nếu chưa có
    cols = {r[0] for r in sql("select column_name from information_schema.columns where table_name='wallets'")}
    c = next(x for x in cols if "Coin" in x)
    g = next(x for x in cols if "Gem" in x or "Diamond" in x)
    sql(f"""update wallets set "{c}"={coin}, "{g}"={gem} where "UserId"='{acc["id"]}'""")


def friends(a, b):
    _, found = api("GET", f"/api/friends/search?q={b['email']}", token=a["token"])
    api("POST", "/api/friends/requests", {"targetUserId": b["id"]}, a["token"])
    _, inbox = api("GET", "/api/friends/requests", token=b["token"])
    return found, inbox


if __name__ == "__main__":
    a, b, c = account("lau", "Lan Học Lâu"), account("ban", "Bình Bạn"), account("moi", "Minh Mới")
    coins(a, 5000, 500)
    print(sql('select column_name from information_schema.columns where table_name=\'wallets\''))
    print(friends(a, b))
