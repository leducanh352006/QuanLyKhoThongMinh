#!/usr/bin/env bash
# Gọi mỗi lần codespace bật lên (postStartCommand, tham số "mo-cong") hoặc mở lại cửa sổ (postAttachCommand).
#  1. Tự lấy bản mới nhất từ GitHub cho nhánh đang dùng, để mọi người mở codespace là có code mới, không phải gõ git pull.
#  2. Chạy ứng dụng ở cổng 5141 nếu chưa chạy; code vừa đổi thì build và chạy lại.
#  3. Tham số "mo-cong" thì đặt thêm cổng 5141 Public; mở lại cửa sổ không đụng tới cổng,
#     để ai đã tắt Public sau khi demo thì cổng vẫn tắt.
cd "$(dirname "$0")/.."

# Giờ Việt Nam: CSDL lưu giờ UTC, ứng dụng đổi ra giờ địa phương của máy chủ khi hiển thị và khi lọc theo ngày.
# Codespaces mặc định chạy giờ UTC nên mọi giờ hiện ra chậm 7 tiếng; đặt múi giờ ở đây để có hiệu lực ngay
# cả với codespace cũ (biến TZ trong docker-compose.yml chỉ áp dụng sau khi dựng lại container).
export TZ="${TZ:-Asia/Ho_Chi_Minh}"

# Hai lệnh postStart và postAttach có thể chạy cùng lúc: khóa để chỉ một lệnh cập nhật và khởi động ứng dụng.
exec 9> /tmp/quanlykho.lock
flock 9

# ---- 1. Tự cập nhật ----
# An toàn: chỉ cập nhật khi không có sửa đổi chưa commit, và chỉ tiến lên (fast-forward), không bao giờ ghi đè việc đang làm.
# Nhánh đã gộp rồi bị xóa trên GitHub (vd. nhánh của một PR cũ) thì chuyển về main.
cap_nhat() {
  if ! git diff --quiet || ! git diff --cached --quiet; then
    echo "Có sửa đổi chưa commit: không tự cập nhật (commit hoặc bỏ sửa đổi rồi mở lại codespace)."
    return
  fi
  if ! timeout 60 git fetch -q --prune origin; then
    echo "Không tải được bản mới từ GitHub (mạng?): chạy bản đang có."
    return
  fi
  local nhanh
  nhanh=$(git rev-parse --abbrev-ref HEAD)
  if [ "$nhanh" = "HEAD" ]; then echo "Không ở nhánh nào (detached HEAD): không tự cập nhật."; return; fi
  if ! git rev-parse -q --verify "refs/remotes/origin/$nhanh" > /dev/null; then
    echo "Nhánh $nhanh không còn trên GitHub (đã gộp): chuyển sang main."
    git switch -q main 2> /dev/null || git switch -q -c main --track origin/main || return
    nhanh=main
  fi
  if git merge -q --ff-only "origin/$nhanh"; then
    echo "Nhánh $nhanh: $(git log -1 --format='%h %s')"
  else
    echo "Nhánh $nhanh có commit riêng chưa đẩy lên GitHub: không tự cập nhật."
  fi
}

truoc=$(git rev-parse HEAD 2> /dev/null)
cap_nhat 2>&1 | sed "s/^/[$(date '+%H:%M:%S')] /" | tee -a /tmp/quanlykho-capnhat.log
sau=$(git rev-parse HEAD 2> /dev/null)

# ---- 2. Chạy ứng dụng ----
# Ứng dụng đang chạy mà chưa có đúng múi giờ (khởi động bởi bản script cũ) cũng phải chạy lại.
sai_mui_gio() {
  local p
  for p in $(pgrep -f '[Q]uanLyKho.Web'); do
    tr '\0' '\n' < "/proc/$p/environ" 2> /dev/null | grep -qx "TZ=$TZ" || return 0
  done
  return 1
}
if pgrep -f '[Q]uanLyKho.Web' > /dev/null && { [ "$truoc" != "$sau" ] || sai_mui_gio; }; then
  echo "Code đã đổi hoặc ứng dụng chưa chạy giờ $TZ: dừng ứng dụng cũ để chạy lại." | tee -a /tmp/quanlykho-capnhat.log
  pkill -f '[Q]uanLyKho.Web'
  for i in $(seq 1 20); do pgrep -f '[Q]uanLyKho.Web' > /dev/null || break; sleep 1; done
fi
if ! pgrep -f '[Q]uanLyKho.Web' > /dev/null; then
  dotnet build src/QuanLyKho.Web -v q > /tmp/quanlykho-build.log 2>&1
  setsid nohup dotnet run --no-build --project src/QuanLyKho.Web --launch-profile http --urls http://0.0.0.0:5141 \
    > /tmp/quanlykho.log 2>&1 < /dev/null &
fi
flock -u 9

[ "$1" = "mo-cong" ] || exit 0

# ---- 3. Cổng Public ----
# Mỗi lần bật lại, Codespaces đưa cổng về Private (chỉ chủ codespace mở được).
# Đặt cổng ngay trong postStartCommand, không chạy nền: thử trên codespace thật (29/11/2026) cho thấy tiến trình nền
# tạo ở bước này bị dừng trước khi kịp chạy, nên cổng không bao giờ được đặt và log rỗng.
# Chờ ứng dụng trả lời (tối đa 3 phút) rồi đặt cổng Public, thử lại 3 lần; không được thì ghi rõ cách làm tay.
{
  for i in $(seq 1 36); do
    curl -s -o /dev/null --max-time 3 http://localhost:5141/ && break
    sleep 5
  done
  for lan in 1 2 3; do
    if timeout 30 gh codespace ports visibility 5141:public -c "$CODESPACE_NAME"; then
      echo "Đã đặt cổng 5141 Public ($(date '+%H:%M:%S'))."
      exit 0
    fi
    sleep 10
  done
  echo "KHÔNG đặt được cổng 5141 Public (xem lỗi ở trên). Làm tay: tab Cổng, chuột phải dòng 5141, Khả năng hiển thị cổng, Public."
  exit 1
} 2>&1 | tee /tmp/quanlykho-cong.log
exit 0   # không làm hỏng bước khởi động codespace nếu đặt cổng thất bại; lỗi đã ghi ở log trên
