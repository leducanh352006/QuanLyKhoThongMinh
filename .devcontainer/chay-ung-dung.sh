#!/usr/bin/env bash
# Chạy ứng dụng ở cổng 5141 nếu chưa chạy. Gọi mỗi lần codespace bật lên hoặc mở lại cửa sổ.
# Tham số "mo-cong" (chỉ dùng khi codespace bật lên) thì đặt thêm cổng 5141 Public; mở lại cửa sổ không đụng tới cổng,
# để ai đã tắt Public sau khi demo thì cổng vẫn tắt.
cd "$(dirname "$0")/.."

if ! pgrep -f '[Q]uanLyKho.Web' > /dev/null; then
  dotnet build src/QuanLyKho.Web -v q > /tmp/quanlykho-build.log 2>&1
  setsid nohup dotnet run --no-build --project src/QuanLyKho.Web --launch-profile http --urls http://0.0.0.0:5141 \
    > /tmp/quanlykho.log 2>&1 < /dev/null &
fi

[ "$1" = "mo-cong" ] || exit 0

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
