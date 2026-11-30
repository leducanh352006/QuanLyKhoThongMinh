# Phần TV4 (Lê Đức Anh): chức năng, nghiệp vụ và hướng dẫn demo

Tài liệu này mô tả từng việc T4-1 đến T4-8 theo đúng code hiện tại (main sau PR #89): việc đó làm ra màn hình hay dịch vụ nào, nghiệp vụ và quy tắc ra sao, và demo thế nào trên CSDL thật `QuanLyKho`.

Phần TV4 là **nền móng** của hệ thống: ba nhóm nghiệp vụ (nhập kho, xuất kho, kiểm kê) và chuyển kho đều dùng chung các dịch vụ này. Khi giảng viên hỏi "sao nhiều chức năng thế", hãy nói rõ: phần lớn T4 không phải màn hình riêng cho người dùng cuối mà là dịch vụ dùng chung (tồn kho, sức chứa, khóa ô, nhật ký, khung gợi ý). Người dùng chỉ thấy 8 mục menu Hệ thống.

Tài khoản demo (mật khẩu là mật khẩu mẫu của nhóm, đặt tại cấu hình `Auth:SeedPassword`; không ghi vào tài liệu):

| Tài khoản | Vai trò | Thấy gì trong menu Hệ thống |
|---|---|---|
| `quantri` | Quản trị viên | Tổng quan, Người dùng, Phân quyền, Kho, Vị trí, Nhật ký, Lịch sử tồn, Gợi ý |
| `quanlykho` | Quản lý kho | Tổng quan, Kho, Vị trí, Lịch sử tồn, Gợi ý |
| `thukho` | Thủ kho | Vị trí (chỉ xem), Gợi ý |
| `nhanvienbh` | Nhân viên bán hàng | Không có mục Hệ thống; chỉ xem và lập phiếu xuất |

---

## T4-1. Khung dự án

**Là gì:** bộ khung để 4 thành viên viết code song song mà không đụng nhau.

**Gồm:**
- **Chia theo Area:** `HeThong` (TV4), `NhapKho`, `XuatKho`, `HangHoa` (kiểm kê, hàng hóa), `DieuChuyen` (chuyển kho). Mỗi Area tự đăng ký dịch vụ của mình qua một lớp `...Module`.
- **Hợp đồng dùng chung** trong `Contracts/`: các interface `IStockService`, `ICapacityService`, `ILockService`, `IAuditService`, `IGoiYService`, `INguoiDungHienTai`, kiểu trả về chung `KetQua` (thành công hoặc thông báo lỗi kèm mã lỗi).
- **Bản giả (Stub)** của từng interface trong `Contracts/Stubs/`: lúc đầu dự án, các nhóm gọi bản giả để làm phần của mình trước khi bản thật xong. Nay mọi bản thật đã thay bản giả.
- **CSDL:** một `KhoDbContext` (EF Core, SQL Server) chung cho mọi Area. Có 22 migration, 30 bảng; khi chạy, ứng dụng tự áp migration và nạp dữ liệu mẫu (seeder) nếu bật cấu hình.
- **Menu theo vai trò:** mỗi Area khai báo mục menu kèm vai trò được thấy.
- **Kiểm thử:** dự án `tests/QuanLyKho.Tests` (xUnit), CI trên GitHub chạy mọi pull request với SQL Server thật.
- **Codespaces:** mở là chạy, tự lấy code mới nhất (`.devcontainer/chay-ung-dung.sh`).

**Demo:** không demo màn hình. Nói 30 giây, mở cây thư mục `src/QuanLyKho.Web/Areas` và `Contracts` để chỉ cách chia việc.

---

## T4-2. Đăng nhập, người dùng, phân quyền

**Màn hình:** Đăng nhập, Hệ thống → Người dùng, Hệ thống → Phân quyền.

**Nghiệp vụ đăng nhập:**
- Đăng nhập bằng tên đăng nhập và mật khẩu, lưu phiên bằng cookie.
- Mật khẩu chỉ lưu dạng băm PBKDF2 (cột `NguoiDung.MatKhauHash`), không ai đọc ngược được, kể cả quản trị CSDL.
- Sai 5 lần trong 15 phút (theo cặp tên đăng nhập và địa chỉ IP) thì bị chặn đăng nhập 15 phút.
- Tên không tồn tại và sai mật khẩu báo cùng một câu, để người lạ không dò được tài khoản nào có thật.
- Tài khoản bị khóa chỉ được báo "đã bị khóa" khi nhập đúng mật khẩu.

**Nghiệp vụ người dùng (chỉ Quản trị viên):**
- Thêm, sửa họ tên, email, số điện thoại, vai trò.
- Khóa, mở khóa tài khoản: tài khoản bị khóa không đăng nhập được, phiên đang mở cũng bị đẩy ra.
- Đặt lại mật khẩu cho người quên.
- Quy tắc mật khẩu: 8–128 ký tự, có cả chữ và số, không trùng tên đăng nhập.
- Mọi thay đổi ghi vào Nhật ký (không ghi mật khẩu).

**Nghiệp vụ phân quyền (chỉ Quản trị viên):**
- Ma trận **vai trò × loại chứng từ × thao tác**: 4 loại chứng từ (NK nhập kho, XK xuất kho, CK chuyển kho, KK kiểm kê) và 5 thao tác (Xem, Thêm, Sửa, Xóa, Duyệt).
- Quyền mặc định:

| Vai trò | NK | XK | CK | KK |
|---|---|---|---|---|
| Quản trị viên | Xem Thêm Sửa Xóa Duyệt | Xem Thêm Sửa Xóa Duyệt | Xem Thêm Sửa Xóa Duyệt | Xem Thêm Sửa Xóa (không Duyệt) |
| Quản lý kho | đủ 5 | đủ 5 | đủ 5 | đủ 5 |
| Thủ kho | đủ 5 | Xem Thêm Sửa | Xem Sửa | Xem Thêm Sửa |
| Nhân viên bán hàng | không | Xem Thêm | không | không |

- Quyền kiểm ở **máy chủ** (thuộc tính `[CanQuyen]` trên từng action), không chỉ ẩn nút: gõ thẳng địa chỉ cũng bị chặn.
- Thêm quy tắc "người lập không tự duyệt phiếu của mình".

**Demo (1 phút):**
1. Đăng nhập `nhanvienbh` → menu chỉ có phiếu xuất. Gõ thẳng `/HeThong/NguoiDung` → bị từ chối.
2. Đăng xuất, đăng nhập `quantri` → Hệ thống → Phân quyền → chọn "Nhân viên bán hàng", chỉ cho thấy cột XK có Xem, Thêm.
3. Người dùng → bấm "Đặt lại mật khẩu" trên một dòng để chỉ chức năng (không cần lưu).

---

## T4-3. Kho và cây vị trí

**Màn hình:** Hệ thống → Kho, Hệ thống → Vị trí (sơ đồ và cây).

**Nghiệp vụ kho:**
- Kho có tên, loại (Kho lưu trữ hoặc Kho bán hàng), địa chỉ, người quản lý, thời gian chờ và trạng thái.
- Quản trị viên thêm kho và ngừng, mở lại kho; Quản lý kho được sửa thông tin.
- Kho ngừng hoạt động không chọn được khi lập phiếu mới.

**Nghiệp vụ vị trí:**
- Cây nhiều cấp theo thực tế, ví dụ Kho tổng → Dãy A → Kệ A1 → Ô A1-01. Ô là cấp thấp nhất, chỉ ô mới chứa hàng.
- Ô có hai loại:
  - **Tiếp nhận:** nơi hàng vừa nhập nằm chờ kiểm và xếp, không giới hạn kích thước. Mỗi kho phải luôn còn ít nhất một ô Tiếp nhận hoạt động.
  - **Lưu trữ:** phải có mã vạch (dán ở ô để quét), dài, rộng, cao (cm) và khối lượng tối đa (kg).
- Tên vị trí không trùng trong cùng cấp cha.
- Ngừng dùng một vị trí: phải ngừng các vị trí con trước.
- Xóa: chỉ khi không còn vị trí con và ô không còn tồn kho; còn tồn thì chỉ cho "Ngừng dùng".
- Thủ kho chỉ xem cây và sơ đồ, không thêm, sửa, khóa (chặn ở máy chủ).
- **Sơ đồ trực quan:** mỗi ô là một ô màu theo mức đầy, bấm vào xem hàng đang có. Có ô "Thử sức chứa": chọn mặt hàng và số lượng, sơ đồ tô màu ô nào nhận được, ô nào không, kèm lý do (xem T4-5).

**Dữ liệu thật:** Kho tổng có Dãy A, Kệ A1 và A2, 3 ô lưu trữ (A1-01, A1-02, A2-01) và 1 Khu tiếp nhận.

**Demo (1 phút):** `quanlykho` → Vị trí → **chọn Kho tổng** (mặc định mở kho đầu danh sách là kho demo trống) → chuyển giữa Sơ đồ và Cây → bấm Ô A2-01 xem tồn.

---

## T4-4. Dịch vụ tồn kho và sổ biến động

**Là gì:** dịch vụ `IStockService` (bản thật `StockService`), **nơi duy nhất được đổi tồn kho**. Nhập, xuất, kiểm kê, chuyển kho đều gọi qua đây, không ai sửa thẳng bảng `TonKho`.

**Hai bảng:**
- `TonKho`: tồn hiện tại theo (lô, ô), gồm `SoLuongTon` (đang có) và `SoLuongGiu` (đã giữ cho phiếu xuất đã duyệt). **Tồn khả dụng = Tồn − Giữ**.
- `BienDongTon` (sổ cái): mỗi lần tăng hoặc giảm ghi một dòng, có loại biến động, số lượng (+/−), chứng từ gây ra, người làm, thời gian. Sổ cái chỉ thêm, không sửa, không xóa.

**Các thao tác:**

| Thao tác | Dùng khi | Tồn | Giữ | Sổ cái |
|---|---|---|---|---|
| `GiuCho` | Duyệt phiếu xuất | không đổi | tăng | không ghi (hàng chưa rời ô) |
| `TraCho` | Hủy phiếu xuất đã duyệt | không đổi | giảm | không ghi |
| `GhiTang` | Nhận hàng, sắp xếp vào ô, nhận chuyển kho, thừa kiểm kê | tăng | – | 1 dòng dương |
| `GhiGiam` | Xuất kho, chuyển đi, thiếu kiểm kê | giảm | giảm nếu lấy từ phần đã giữ | 1 dòng âm |
| `ChuyenO` | Đổi ô một lô | ô nguồn giảm, ô đích tăng | – | 2 dòng (âm và dương), loại Đổi ô |

- Loại biến động: Nhận hàng, Sắp xếp, Xuất kho, Chuyển đi, Nhận chuyển, Đổi ô, Hoàn tác.
- **Quy tắc chặn:** không giữ hoặc giảm vượt tồn khả dụng; ô đang khóa thì từ chối (xem T4-5); mọi thay đổi trong một giao dịch, lỗi giữa chừng thì hoàn tác hết. Hàng ở ô Tiếp nhận không tính vào tồn khả dụng khi bán; chỉ phiếu trả lại hàng mua mới lấy hàng không đạt từ ô đó.

**Demo:** dịch vụ không có màn hình riêng; demo qua T4-6. Khi duyệt một phiếu xuất (phần của nhóm xuất kho), chỉ cho thấy tồn khả dụng của ô giảm.

---

## T4-5. Sức chứa ô và khóa ô

**Là gì:** hai dịch vụ `ICapacityService` và `ILockService`, được gọi khi sắp xếp hàng vào ô, khi gợi ý xếp hàng (G2) và khi kiểm kê.

**Nghiệp vụ sức chứa (ô Lưu trữ):** ô nhận thêm q đơn vị một mặt hàng khi đủ cả ba điều kiện:
1. **Lọt lòng ô:** một đơn vị (dài × rộng × cao) phải đặt vừa trong lòng ô, được xoay hộp theo 6 hướng (so 3 cạnh đã sắp xếp của hàng với 3 cạnh đã sắp xếp của ô).
2. **Thể tích:** q × thể tích một đơn vị ≤ thể tích ô − thể tích đã dùng.
3. **Khối lượng:** q × khối lượng một đơn vị ≤ khối lượng tối đa − khối lượng đã dùng.

"Đã dùng" gồm hàng đang nằm trong ô **cộng** hàng đã duyệt xếp vào ô nhưng chưa quét xác nhận, nên hai lệnh xếp không cùng chiếm một chỗ trống. Không đủ thì báo rõ lý do (kích thước, thể tích hay khối lượng).

**Nghiệp vụ khóa ô:**
- Khóa ô khi kiểm kê: ô khóa thì không nhập, xuất, chuyển, giữ chỗ được; chỉ chứng từ kiểm kê được điều chỉnh tồn ô đó.
- Không khóa được ô đang có hàng giữ chỗ cho phiếu xuất chưa hoàn tất (tránh làm kẹt phiếu đã duyệt).
- Mở khóa khi kiểm kê xong.

**Demo (1 phút):**
1. Vị trí → Kho tổng → ô "Thử sức chứa": chọn Tai nghe Bluetooth, số lượng nhỏ → các ô hiện "nhận được"; tăng số lượng lớn (ví dụ 100) → Ô A2-01 báo vượt khối lượng.
2. Bấm "Khóa kiểm kê" một ô trống → ô chuyển trạng thái khóa → bấm "Mở khóa kiểm kê".

---

## T4-6. Lịch sử biến động tồn

**Màn hình:** Hệ thống → Lịch sử tồn (Quản trị viên, Quản lý kho), chỉ đọc.

**Nghiệp vụ:**
- Xem từng dòng sổ cái, mới nhất trước: thời gian, lô, ô, loại biến động, số lượng (+/−), chứng từ, người làm.
- Lọc theo lô, ô, loại biến động, loại chứng từ, **số phiếu** (gõ `NK000361` là ra mọi biến động của phiếu đó), khoảng ngày. Có phân trang.
- **Đối chiếu** (`/HeThong/LichSuTon/DoiChieu`): cộng dồn sổ cái theo từng (lô, ô) rồi so với bảng `TonKho`. Khớp hết thì báo "Khớp"; lệch thì liệt kê dòng lệch. Đây là bằng chứng tồn kho không bị sửa ngoài luồng.

**Demo (30 giây):** `quanlykho` → Lịch sử tồn → gõ số phiếu `NK000361` → thấy dòng Nhận hàng 5 tai nghe vào Khu tiếp nhận. Bấm Đối chiếu → "Khớp".

---

## T4-7. Nhật ký thao tác và tệp đính kèm

**Nhật ký** (Hệ thống → Nhật ký, chỉ Quản trị viên):
- Các nhóm gọi chung `IAuditService.Ghi(...)` mỗi khi đăng nhập, tạo, sửa, duyệt, hủy chứng từ, đổi người dùng, khóa ô...
- Mỗi dòng ghi ai, làm gì, lúc nào, trên chứng từ nào, chi tiết thêm. Không bao giờ ghi mật khẩu.
- Lọc theo người, thao tác, số phiếu, khoảng ngày. Chỉ thêm, không sửa, không xóa.

**Đính kèm** (thành phần dùng chung, nhúng dưới phiếu nhập, kiểm tra hàng nhập, sắp xếp, phiếu xuất, xác nhận xuất, phiếu kiểm, kiểm đếm, phát sinh, phiếu chuyển):
- Đính biên bản, ảnh hàng hỏng, hóa đơn vào đúng chứng từ.
- Tối đa 10 MB; chỉ nhận pdf, ảnh (png, jpg, jpeg, gif, webp), txt, csv, doc, docx, xls, xlsx. Tên tệp được làm sạch.
- Tải lại phải có quyền Xem loại chứng từ đó. Việc đính kèm cũng ghi Nhật ký.

**Demo (1 phút):**
1. Mở phiếu nhập NK000361 → mục Tệp đính kèm → chọn một ảnh hoặc pdf nhỏ → Đính kèm → bấm tải lại.
2. Đăng nhập `quantri` → Nhật ký → lọc số phiếu `NK000361` → thấy Tạo, Xác nhận, Kiểm tra hàng nhập, Đính kèm theo đúng người và giờ.

---

## T4-8. Khung gợi ý AI

**Là gì:** khung chung để mọi gợi ý AI đi qua cùng một quy trình **"AI đề xuất, người duyệt"**. TV4 làm khung; G1 (lấy hàng từ lô và ô nào khi xuất) và G2 (xếp hàng vào ô nào khi nhập) là các nhóm khác cắm vào.

**Nghiệp vụ:**
- Gợi ý được lưu (bảng `GoiYAI`, `ChiTietGoiY`) với trạng thái **Chờ duyệt**. Mỗi dòng có lý do viết bằng lời thường ("Vì lô này hết hạn sớm nhất...", "Mức phù hợp 78/100...").
- Người có quyền chọn một trong ba:
  - **Duyệt:** hệ thống tự làm bước tiếp theo (G1 giữ chỗ và khóa phiếu xuất; G2 lập lệnh sắp xếp).
  - **Sửa rồi duyệt:** đổi số lượng hoặc ô trước khi duyệt; lưu cả bản AI và bản người sửa.
  - **Từ chối:** ghi lý do, làm tay như bình thường.
- Trước khi làm theo, hệ thống **kiểm lại ràng buộc** (tồn, sức chứa, ô khóa), vì gợi ý có thể đã cũ.
- **AI lỗi không chặn nghiệp vụ** (`GoiYAnToan`): tạo gợi ý thất bại thì báo và người dùng vẫn làm tay được.
- Thành phần duyệt dùng chung `DuyetGoiY` được nhúng vào màn hình phiếu xuất và sắp xếp.
- Trang **Gợi ý** liệt kê mọi gợi ý, lọc theo loại và trạng thái. Trang **Hiệu quả gợi ý** đo tỷ lệ duyệt nguyên, sửa rồi duyệt, từ chối.

**Demo (1 phút, đi kèm phần xuất kho của nhóm khác):** lập phiếu xuất loại Khác → "Gợi ý lô, ô để lấy hàng" → khung gợi ý hiện bên dưới với lý do → Duyệt → phiếu chuyển Đã duyệt và tồn được giữ chỗ. Mở Hệ thống → Gợi ý → Xem hiệu quả gợi ý.

---

## Thứ tự demo gợi ý cho phần TV4 (khoảng 6 phút)

1. T4-2: menu theo vai trò, phân quyền (1 phút).
2. T4-3 và T4-5: Vị trí → Kho tổng → sơ đồ, thử sức chứa, khóa và mở ô (2 phút).
3. T4-6: Lịch sử tồn theo số phiếu, Đối chiếu "Khớp" (30 giây).
4. T4-7: đính kèm vào phiếu, tra Nhật ký (1 phút).
5. T4-8: khung duyệt gợi ý trên phiếu xuất (1 phút).
6. T4-1, T4-4: nói về kiến trúc khi được hỏi (30 giây).

## Những thứ có trong code nhưng không phải chức năng người dùng

Khi giảng viên chê "nhiều chức năng", phân biệt rõ. Các công cụ của nhóm phát triển nay **mặc định ẩn** (cờ `CongCuThu:Bat`, chỉ bật được ở Development):

| Thứ | Là gì | Người dùng có thấy không |
|---|---|---|
| `ThuNghiemController` và 3 trang thử (quét mã, gợi ý, đính kèm) | Trang thử thành phần cho nhóm phát triển | Không; trả 404 trừ khi bật cờ |
| Mục "Công cụ thử" ở trang Gợi ý (Tạo gợi ý mẫu, Giả lập gợi ý lỗi) | Công cụ tạo dữ liệu thử cho khung gợi ý | Không, trừ khi bật cờ |
| Dòng "Tài khoản mẫu" dưới trang đăng nhập; "Môi trường", "Dữ liệu mẫu", "Dành cho nhóm phát triển" ở trang chủ | Thông tin cho nhóm phát triển | Không, trừ khi bật cờ |
| `Contracts/Stubs`, các store `BoNho...` | Bản giả để chạy, kiểm thử khi chưa có SQL Server | Không; có SQL thì không dùng |
| Kho "Kho demo T4-3", "Shoppe Express" | Dữ liệu thử còn trong CSDL, không phải chức năng | Có trong danh sách kho |
