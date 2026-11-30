# Area HeThong: đăng nhập, người dùng, phân quyền (việc T4-2, issue #40)

Người phụ trách: TV4 Lê Đức Anh. Báo cáo: Bảng 2.2 (vai trò), 2.16 và 2.17 (miền giá trị, ràng buộc), 2.19 (VaiTro, PhanQuyen, NguoiDung).

## Đã làm

- Đăng nhập, đăng xuất bằng cookie. Mật khẩu chỉ lưu bản băm (PBKDF2 của ASP.NET Core, cột `MatKhauHash`).
- Bốn vai trò: Quản trị viên, Quản lý kho, Thủ kho, Nhân viên bán hàng.
- Phân quyền theo vai trò và loại chứng từ (NK, XK, CK, KK) với năm cờ Xem, Thêm, Sửa, Xóa, Duyệt, kiểm ở **phía máy chủ**.
- Hàm chung chặn người lập tự duyệt phiếu của mình.
- Màn hình: đăng nhập, quản lý người dùng (thêm, sửa, khóa, mở khóa, đặt lại mật khẩu), gán quyền theo vai trò.
- Cả ứng dụng mặc định **yêu cầu đăng nhập**. Controller mới của mọi nhóm tự được bảo vệ, không cần nhớ gắn `[Authorize]`.

## Các nhóm khác dùng thế nào

Có ba công cụ, đều nằm trong `Contracts/PhanQuyen.cs`. Không ai cần sửa `Program.cs` hay file của Area này.

### 1. Thuộc tính `[CanQuyen]`: chặn theo quyền chứng từ

```csharp
[Area("XuatKho")]
public class PhieuXuatController : Controller
{
    [CanQuyen(LoaiChungTu.XK, QuyenThaoTac.Xem)]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    [CanQuyen(LoaiChungTu.XK, QuyenThaoTac.Duyet)]
    public async Task<IActionResult> Duyet(int id) { /* ... */ }
}
```

- Đặt trên Controller hoặc Action. Đặt nhiều thuộc tính thì phải thỏa **tất cả**.
- Chưa đăng nhập thì chuyển tới trang đăng nhập. Đã đăng nhập mà thiếu quyền thì vào trang "Không đủ quyền" (mã 403).
- Gọi bằng AJAX/fetch (header `X-Requested-With: XMLHttpRequest` hoặc `Accept: application/json`) thì trả thẳng 401 hoặc 403, không chuyển hướng.
- Quyền đọc từ bảng `PhanQuyen`, có nhớ tạm 5 phút và được làm mới ngay khi quản trị viên lưu phân quyền. Không đăng nhập lại cũng có hiệu lực.

### 2. `IPhanQuyenService`: hỏi quyền bằng code trong Service

```csharp
var kq = await phanQuyen.KiemTra(LoaiChungTu.XK, QuyenThaoTac.Duyet, ct);
if (!kq.ThanhCong) return kq;                 // kq.ThongBao: "Bạn không có quyền duyệt phiếu xuất."
bool co = await phanQuyen.CoQuyen(maVaiTro, LoaiChungTu.CK, QuyenThaoTac.Them, ct);
```

### 3. `QuyTacDuyet`: người lập không tự duyệt (Bảng 2.17 dòng 8)

Gọi ở phía máy chủ ngay trước khi ghi trạng thái duyệt:

```csharp
var guard = QuyTacDuyet.KiemTra(hienTai.Lay()!.MaND, phieu.MaNguoiLap, "phiếu xuất");   // phiếu xuất: MaNguoiLap
if (!guard.ThanhCong) return guard;                                                      // MaLoi = "TU_DUYET"
// dòng kiểm kê: truyền MaNguoiDem của DongKiem thay cho MaNguoiLap
```

### Việc khác hay gặp

| Cần | Làm |
|---|---|
| Biết ai đang thao tác | Inject `INguoiDungHienTai` (đã là bản thật, đọc từ cookie). `Lay()` trả `null` nếu chưa đăng nhập. |
| Mở một action cho người chưa đăng nhập | `[AllowAnonymous]` (chỉ nên dùng cho đăng nhập, trang lỗi). |
| Chỉ cho một vai trò | `[Authorize(Roles = VaiTroTen.QuanTriVien)]` (dùng cho việc không gắn với chứng từ, như quản trị). |
| Ghi nhật ký thao tác | `IAuditService.Ghi(...)` như cũ. |

Lưu ý: POST nào cũng nên có `[ValidateAntiForgeryToken]` (form Razor tự sinh token). Không đặt `[CanQuyen]` thay cho kiểm tra trạng thái phiếu; chúng là hai lớp khác nhau.

## Tài khoản mẫu và cấu hình

Mật khẩu mẫu **không nằm trong repo**. Đặt bằng User Secrets hoặc biến môi trường (cùng một mật khẩu cho cả 4 tài khoản, cần ít nhất 8 ký tự, có chữ và số):

```
cd src/QuanLyKho.Web
dotnet user-secrets set "Auth:SeedPassword" "<mật khẩu bạn chọn>"
```

Hoặc `Auth__SeedPassword=...` làm biến môi trường. Thiếu hoặc yếu thì không tạo tài khoản mẫu và ứng dụng ghi cảnh báo.

| Tài khoản | Vai trò |
|---|---|
| `quantri` | Quản trị viên |
| `quanlykho` | Quản lý kho |
| `thukho` | Thủ kho |
| `nhanvienbh` | Nhân viên bán hàng |

**Nơi lưu người dùng:**

- Có `ConnectionStrings:KhoDb`: dùng SQL Server qua EF Core. Phải áp migration và nạp dữ liệu mẫu (mục dưới).
- Chưa có chuỗi kết nối **và** môi trường Development: dùng kho trong bộ nhớ nạp từ `SeedData` (mất khi tắt ứng dụng), để mọi người đăng nhập và làm việc ngay.
- Chưa có chuỗi kết nối và không phải Development: không chạy (báo lỗi rõ ràng), để không vô tình chạy thật mà không có nơi lưu.

## Ma trận quyền mặc định

Nạp lúc seed, chỉ thêm dòng còn thiếu, **không đè** quyền quản trị viên đã chỉnh. Xem `Services/QuyenMacDinh.cs`.

| Vai trò | NK (nhập) | XK (xuất) | CK (chuyển) | KK (kiểm kê) |
|---|---|---|---|---|
| Quản trị viên | Xem Thêm Sửa Xóa Duyệt | Xem Thêm Sửa Xóa Duyệt | Xem Thêm Sửa Xóa Duyệt | Xem Thêm Sửa Xóa (không Duyệt) |
| Quản lý kho | tất cả 5 quyền | tất cả 5 quyền | tất cả 5 quyền | tất cả 5 quyền |
| Thủ kho | Xem Thêm Sửa Xóa Duyệt | Xem Thêm Sửa | Xem Sửa | Xem Thêm Sửa |
| Nhân viên bán hàng | không | Xem Thêm | không | không |

**GIẢ ĐỊNH cần nhóm xác nhận.** Bảng 2.2 mô tả nhiệm vụ bằng lời, chưa nói rõ từng cờ, nên các ô trên là cách quy đổi của T4-2:

- Thủ kho có Duyệt trên NK vì duyệt gợi ý G2 (xếp hàng) thuộc phiếu nhập. Quản lý kho có Duyệt trên XK, CK, KK vì duyệt phiếu xuất cùng G1 và phát sinh kiểm kê.
- Quản trị viên "toàn quyền" theo Bảng 2.2, trừ Duyệt phát sinh kiểm kê.
- Ma trận chỉ có 4 loại chứng từ nên **chưa có cờ riêng** cho: duyệt gợi ý G1, G2, lấy hàng, quét xác nhận, "xem tồn và vị trí" của Nhân viên bán hàng. Các nhóm nên chốt gắn vào cờ nào (ví dụ G1 gắn XK.Duyệt, G4 gắn CK.Duyệt) rồi dùng `[CanQuyen]` tương ứng.
- Quyền duyệt phát sinh của phiếu kiểm **chỉ gán cho Quản lý kho** (Bảng 2.2, ghi chú dưới bảng). Hệ thống từ chối lưu nếu gán cho vai trò khác.

## Quy tắc đã cài (thêm ngoài danh sách của issue, để tránh khóa nhầm hệ thống)

- Có Thêm, Sửa, Xóa hoặc Duyệt thì phải có Xem.
- Không tự khóa tài khoản của mình, không tự đổi vai trò của mình.
- Không khóa hoặc hạ vai trò Quản trị viên hoạt động cuối cùng.
- Khóa tài khoản hoặc đổi vai trò có hiệu lực **ngay** với phiên đang đăng nhập: mỗi yêu cầu kiểm lại tài khoản (nhớ tạm 30 giây, xóa ngay khi khóa hoặc đổi vai trò).
- Sai mật khẩu 5 lần trong 15 phút thì khóa đăng nhập của cặp (tên đăng nhập, IP) 15 phút. Thông báo sai mật khẩu và tên không tồn tại giống hệt nhau.
- Màn hình quản lý người dùng và phân quyền kiểm theo **vai trò** (không theo bảng PhanQuyen), nên không ai tự gỡ quyền của chính các màn hình này mà bị khóa ngoài.
- Nhật ký: đăng nhập, đăng xuất, thêm, sửa, khóa, mở khóa, đặt lại mật khẩu, đổi phân quyền (không ghi mật khẩu).

## Dùng SQL Server

1. Cập nhật nhánh theo `main` mới nhất, rồi tạo migration (xung đột migration thì người gộp sau tạo lại, xem README gốc):

   ```
   dotnet ef migrations add HeThongNguoiDungPhanQuyen --project src/QuanLyKho.Web
   ```

2. Trong `appsettings.Development.json` bật `Database:MigrateOnStartup` và `Database:SeedOnStartup`, đặt `Auth:SeedPassword`, rồi chạy. `HeThongSeeder` chạy đầu tiên (`ThuTu = 1`), giữ nguyên `MaVaiTro`, `MaND` của `SeedData` (ví dụ `Kho.MaQuanLy = 2`), chạy lại nhiều lần không sao.

## Cấu trúc

```
Areas/HeThong/
  Controllers/   TaiKhoan (đăng nhập), NguoiDung, PhanQuyen, TrangChu, ThuNghiem (chỉ Development, bật CongCuThu:Bat)
  Models/        Entity + cấu hình EF (VaiTro, PhanQuyen, NguoiDung), DbSet, ViewModel
  Services/      MatKhauService, TaiKhoanService, PhanQuyenService, NguoiDungQuanLyService,
                 IHeThongStore (EfHeThongStore, BoNhoHeThongStore), HeThongSeeder,
                 XacThucCookie, CanQuyenAuthorization, QuyenMacDinh
  Views/         TaiKhoan, NguoiDung, PhanQuyen
Contracts/PhanQuyen.cs    IPhanQuyenService, [CanQuyen], QuyTacDuyet
```

Nghiệp vụ chỉ biết `IHeThongStore`, nên kiểm thử chạy được không cần SQL Server.

## Kiểm thử

```
dotnet test --filter "FullyQualifiedName~HeThong"
```

Gồm mật khẩu, đăng nhập và chặn dò mật khẩu, phiên, quản lý người dùng, ma trận quyền, chính sách `[CanQuyen]` qua DI, và quy tắc cấu trúc (Controller của Area này phải có kiểm quyền, POST phải có chống giả mạo yêu cầu).

## Chưa làm, để việc sau

- `IAuditService` vẫn là bản giả của T4-1 (nhật ký trong bộ nhớ). Khi có bản thật ghi vào `NhatKyThaoTac`, các lệnh ghi nhật ký ở đây tự đi vào bảng.
- Đổi mật khẩu bởi chính người dùng, quên mật khẩu qua email, đăng nhập nhiều bước.
- Hủy phiên đang mở khi đặt lại mật khẩu (hiện chỉ khóa tài khoản và đổi vai trò có hiệu lực ngay). Bảng NguoiDung theo báo cáo chưa có cột dấu phiên (security stamp).
- Chống giả mạo yêu cầu (CSRF) tự động cho toàn ứng dụng: hiện từng POST của Area này gắn `[ValidateAntiForgeryToken]`. Có thể bật bộ lọc `AutoValidateAntiforgeryToken` toàn cục khi các nhóm đã quen.

---

# Kho và cây vị trí (việc T4-3, issue #39)

Báo cáo: Bảng 2.20 (Kho, ViTri), mục 2.8.1 (vị trí nhiều cấp; kích thước và khối lượng), Bảng 2.17 dòng 1 (hàng chỉ nằm ở ô, cấp con thấp hơn cấp cha).

## Đã làm

- CRUD Kho (`KhoController`, `KhoService`). Thêm kho **tự tạo kèm một ô Khu tiếp nhận** nên luôn đúng tiêu chí "mỗi kho có khu tiếp nhận" ngay từ lúc tạo.
- Cây vị trí nhiều cấp (`ViTriController`, `ViTriService`): thêm, sửa, khóa (xóa mềm), xóa cứng. Cấp con phải thấp hơn cấp cha và được phép bỏ qua cấp (seed "Khu tiếp nhận" là một ví dụ: một ô gốc, không qua Dãy/Kệ).
- Đường dẫn đầy đủ (`Kho ▷ Dãy A ▷ Kệ A1 ▷ Ô A1-01`) hiện **ngay trên cây**, không chỉ ở trang Sửa.
- Ràng buộc đã cài, khớp CHECK ở Bảng 2.20: chỉ ô có `LoaiViTri`, `MaVachO`, kích thước; ô Lưu trữ bắt buộc đủ 4 kích thước dương; ô Tiếp nhận và các cấp khác để trống các cột đó.
- Không khóa (xóa mềm) được khu tiếp nhận hoạt động cuối cùng của một kho (kể cả đổi nó sang Lưu trữ khi sửa), không khóa được vị trí còn con đang hoạt động hoặc ô còn hàng; không thêm vị trí vào kho hoặc cấp cha đang ngừng hoạt động, không mở lại vị trí khi cấp cha đang ngừng.
- Xóa cứng chỉ khi không còn vị trí con, nếu là ô thì chưa có tồn hiện tại, và không có dữ liệu nào tham chiếu tới (sổ cái, dòng tồn, phiếu, gợi ý): khóa ngoại của CSDL chặn và màn hình báo rõ, không lỗi 500.
- Thủ kho chỉ xem cây vị trí: thêm, sửa, khóa, mở lại, khóa/mở kiểm kê, xóa đều chặn ở máy chủ cho Quản trị viên và Quản lý kho.

## Cấu trúc dữ liệu

`ViTri` tự tham chiếu qua `MaViTriCha`. Để bảo đảm cấp con luôn cùng kho với cấp cha, bảng có khóa thay thế `(MaViTri, MaKho)` và khóa ngoại kép tự tham chiếu `(MaViTriCha, MaKho) → (MaViTri, MaKho)`. `MaViTriCha` cho phép NULL (gốc); SQL Server bỏ qua ràng buộc khóa ngoại kép khi một cột trong khóa là NULL, nên vị trí gốc không bị chặn.

## Các nhóm khác dùng thế nào

Không có hợp đồng mới trong `Contracts/`: các nhóm khác chỉ cần biết **mã** `MaKho`, `MaViTri` (đã có sẵn trong `SeedData/SeedDataSet.cs`, giữ nguyên qua `KhoViTriSeeder`). Muốn đọc thông tin vị trí (ví dụ hiển thị đường dẫn trên phiếu), tạm thời đọc thẳng `SeedDataSet.ViTri`/`TimViTri` như các bản giả trong `Contracts/Stubs` đang làm; khi cần một dịch vụ dùng chung thật sự (ví dụ `IViTriLookupService` để tránh phụ thuộc trực tiếp vào `Areas/HeThong`), hãy nêu trong issue #39 để bổ sung — chưa có nhu cầu cụ thể nên chưa thêm hợp đồng này.

## Giới hạn đã biết

- **Sửa vị trí chưa cho đổi cấp hoặc đổi cấp cha** (chỉ sửa tên, loại ô, mã vạch, kích thước). Di chuyển cả nhánh sang cấp cha khác chưa làm, vì phải kiểm lại ràng buộc cấp cho toàn bộ cây con — nêu trong issue #39 nếu cần.
- **Thêm kho và thêm khu tiếp nhận không chạy trong một giao dịch.** Nếu bước tạo khu tiếp nhận lỗi (rất hiếm, ví dụ trùng mã vạch tự sinh), kho vẫn được tạo và ứng dụng báo rõ để vào màn Vị trí thêm thủ công.
- **`DangKhoa` (khóa ô khi kiểm kê) chỉ là cột lưu trữ**, T4-3 không có màn hình thao tác cột này — đó là việc của nhóm Kiểm tra hàng hóa qua `ILockService` (đã có bản giả `LockServiceStub`).

## Kiểm thử

```
dotnet test --filter "FullyQualifiedName~KhoViTri"
```

47 test: thứ tự cấp vị trí (Bảng 2.16), ràng buộc kích thước theo loại ô, khu tiếp nhận tự tạo và không khóa được cái cuối cùng, xóa cứng chỉ khi chưa có tồn, dựng cây và đường dẫn đầy đủ, quy tắc cấu trúc Controller.

# Tồn kho và sổ cái (việc T4-4, issue #35)

Báo cáo: mục 2.8.1 (Tồn kho và sổ cái), Bảng 2.21.

## Đã làm

- Bảng `TonKho` (khóa `MaLo, MaViTri`: `SoLuongTon`, `SoLuongGiu`) và `BienDongTon` (sổ cái, chỉ thêm) qua EF Core Code First, FK tới `LoHang` (Area HangHoa) và `ViTri`/`NguoiDung` (Area này); ràng buộc CHECK khớp Bảng 2.16/2.17 (không âm, giữ không vượt tồn, số lượng sổ cái khác 0, miền giá trị LoaiBienDong/LoaiCT).
- `StockService : IStockService` (`Areas/HeThong/Services/StockService.cs`) thay `StockServiceStub` khi đã cấu hình `ConnectionStrings:KhoDb` (giống mẫu `IKhoViTriStore` ở T4-3); môi trường Development chưa cấu hình DB vẫn dùng `StockServiceStub`.
- Mỗi lần đổi tồn là một giao dịch (tham gia giao dịch của nơi gọi nếu đã mở sẵn trên cùng `KhoDbContext`), ghi đúng một dòng `BienDongTon` (hai dòng với `ChuyenO`) cùng lúc với `TonKho`.
- **Chống tranh chấp:** khóa lạc quan trên `TonKho.PhienBan` (rowversion) — câu UPDATE của EF luôn kèm điều kiện "còn đúng phiên bản vừa đọc"; thao tác thua thử lại tối đa 5 lần với số liệu mới nhất. Đã kiểm tay: 20 luồng cùng giữ chỗ 1 đơn vị trên tồn 10 cho ra đúng 10 thành công, 10 bị từ chối, không âm.
- **Chống ghi hai lần khi bị gọi lại:** trước khi ghi `GhiTang`/`GhiGiam`/`ChuyenO`, kiểm sổ cái đã có đúng dòng (chứng từ, loại biến động, lô, ô, số lượng) chưa; có rồi thì trả thành công mà không ghi lại.
- Hàng ở ô loại Tiếp nhận chưa tính vào tồn khả dụng: `GiuCho` và `GhiGiam` loại Xuất kho, Chuyển đi từ ô Tiếp nhận bị từ chối (bản thật và bản giả); muốn đưa lên kệ thì `ChuyenO`. Ô đã ngừng hoạt động không nhận thêm hàng (`GhiTang`, ô đích của `ChuyenO`). `LayTonTheoViTri`, `DoiChieuSoCai` vẫn trả đúng số đã ghi ở mọi ô.
- `TonKhoSeeder` (`ThuTu = 6`, chạy sau `LoHangSeeder`) nạp tồn mẫu kèm một dòng `BienDongTon` loại Nhận hàng (chứng từ giả NK số 0) cho mỗi dòng, để sổ cái khớp `TonKho` ngay từ đầu.
- Thêm migration `LoHangBangThat` tách riêng: bảng `LoHang` (T3-3) có cấu hình Entity nhưng chưa từng có migration tạo bảng trên `main`; đã tách để không lẫn vào migration của T4-4.

## Các nhóm khác dùng thế nào

Không đổi `IStockService`/`Contracts/Stubs/StockServiceStub` — bản thật thay bản giả qua DI, không ai cần sửa code đang gọi `IStockService`.

## Giới hạn đã biết

- **Không có idempotency key riêng.** Chống ghi hai lần dựa trên so khớp đúng (chứng từ, loại biến động, lô, ô, số lượng) đã có trong sổ cái; hai lời gọi hợp lệ nhưng khác số lượng cho cùng chứng từ (ví dụ sửa số lượng rồi gọi lại) sẽ ghi thêm, không bị coi là trùng.
- **`GiuCho`/`TraCho` không chống gọi lại trùng** (không ghi sổ cái nên rủi ro thấp hơn, nhưng gọi lại `GiuCho` hai lần sẽ giữ chỗ hai lần nếu nơi gọi không tự kiểm).
- **Chưa có màn hình** (xem việc Lịch sử biến động tồn, nêu trong issue #35 nếu cần trước).

## Kiểm thử

```
dotnet test --filter "FullyQualifiedName~StockServiceStub"
```

17 test hành vi bắt buộc (bản giả phải cư xử như bản thật): giữ/trả chỗ, vượt tồn bị từ chối kèm "cần bao nhiêu, còn bao nhiêu", ghi tăng/giảm đúng sổ cái, giảm từ phần giữ chỗ hoặc từ khả dụng, đổi ô tồn tổng không đổi, 100 luồng giữ chỗ đồng thời không làm tồn âm, đối chiếu sổ cái khớp `TonKho`. Bản thật (`StockService`, EF Core) đã kiểm tay trên SQL Server thật với cùng các tình huống (xem mục "Đã làm" phía trên) vì môi trường kiểm thử của dự án chưa có SQL Server/Sqlite cho các lớp `Ef*`, giống `EfKhoViTriStore` ở T4-3 cũng không có kiểm thử trực tiếp.

# Nhật ký thao tác và đính kèm (việc T4-7, issue #33)

Báo cáo: Bảng 2.26 (NhatKyThaoTac, TepDinhKem), Bảng 2.3 dòng 7.

## Đã làm

- Bảng `NhatKyThaoTac` (chỉ thêm) và `TepDinhKem` qua EF Core; `LoaiCT`, `MaCT` cùng null hoặc cùng có giá trị (CHECK), không có khóa ngoại tới chứng từ.
- `AuditService : IAuditService` thay `AuditServiceStub` (không đổi interface). Ghi cùng `KhoDbContext` của nơi gọi nên hoàn tác nghiệp vụ thì dòng nhật ký cũng hoàn tác. Mọi service Area HeThong, HangHoa, NhapKho đã gọi qua đây.
- Màn hình **Nhật ký** (`/HeThong/NhatKy`, chỉ Quản trị viên): lọc theo người, loại thao tác, loại và mã chứng từ, khoảng ngày; phân trang.
- Đính kèm: `ITepDinhKemQuanLy`, thành phần dùng chung `DinhKem`. Nhóm khác nhúng vào view phiếu của mình:
  `@await Component.InvokeAsync("DinhKem", new { loai = LoaiChungTu.NK, maCT = Model.MaPN })`.
  Xem danh sách cần quyền Xem, đính kèm cần quyền Thêm hoặc Sửa trên loại chứng từ đó (kiểm ở máy chủ); mỗi lần đính kèm ghi nhật ký "Đính kèm tệp".
- Tệp lưu ngoài `wwwroot` và ngoài git, tại `App_Data/dinh-kem` (đổi bằng `Storage:TepDinhKem`); tên lưu là GUID nên không trùng hay thoát thư mục; chỉ nhận pdf, ảnh, txt, csv, doc(x), xls(x), tối đa 10 MB; tải về luôn là tệp đính kèm (`nosniff`).
- Trang thử (chỉ Development, bật `CongCuThu:Bat=true`): `/HeThong/ThuNghiem/DinhKem?loai=NK&maCT=1`.

## Giới hạn đã biết

- Kiểm chứng từ tồn tại qua `IChungTuTonTai` (đã có bản cho NK); XK, CK, KK chưa có bản nào nên chưa kiểm, nhóm sở hữu đăng ký bản của mình. Quyền kiểm theo loại chứng từ, không theo người lập.
- Chưa có xóa tệp đính kèm (nhật ký và đính kèm đều chỉ thêm).

# Khung gợi ý AI dùng chung (việc T4-8, issue #32)

Báo cáo: mục 1.1.5, 1.2.4 (vòng đời gợi ý), Bảng 1.3 (bài toán G1, G2; G3, G4 đã bỏ), Bảng 2.26.

## Đã làm

- Bảng `GoiYAI` và `ChiTietGoiY` qua EF Core, đúng tên cột ở issue. CHECK: loại G1, G2; trạng thái theo Bảng 2.16; đã xử lý thì phải có người duyệt và thời điểm, chưa xử lý thì không; tham chiếu phiếu theo loại (G1 đúng một phiếu xuất, G2 đúng một phiếu nhập); số lượng dương; lý do không rỗng; kho đi khác kho đến.
- `GoiYService : IGoiYService` thay `GoiYServiceStub` (không đổi interface). Hàm lưu gợi ý trong interface tên là `Tao` (issue ghi `Luu`).
- **Ba cách xử lý**: Duyệt, Sửa rồi duyệt, Từ chối (kèm lý do, ghi vào nhật ký). Thẩm quyền kiểm ở máy chủ theo `QuyTacGoiY`: G1 là Quản lý kho; G2 là Thủ kho; Quản trị viên xử lý được mọi loại.
- **Tự tạo thao tác**: khi duyệt, khung gọi `IGoiYHandler` của nhóm sở hữu (G1 nhóm 3, G2 nhóm 2). Handler chỉ cần trả phiếu nó tạo; ô để trống thì giữ tham chiếu cũ.
- **Một giao dịch, một người thắng**: đổi trạng thái là lệnh có điều kiện "đang Chờ duyệt", chạy cùng giao dịch với handler. Hai người duyệt cùng lúc thì handler chỉ chạy một lần, người kia nhận "đã xử lý". Handler thất bại hoặc ném lỗi thì hoàn tác hết, kể cả dữ liệu handler đã ghi trên cùng `KhoDbContext`; gợi ý vẫn Chờ duyệt. Nếu nơi gọi đã mở giao dịch thì khung dùng điểm lưu.
- **Đường lui**:
  - `GoiYAnToan.Chay(...)` (Contracts): bọc lời gọi thuật toán AI; lỗi hoặc quá 10 giây thì trả `MaLoiDichVu.AiKhongDung` kèm thông báo "làm tay", không bao giờ ném lỗi ra màn hình.
  - Chưa có handler hoặc handler lỗi thì báo làm tay; quy trình phiếu không phụ thuộc gợi ý.
- **Sửa rồi duyệt**: dòng gốc của AI giữ nguyên để so sánh. Cột thêm `ChiTietGoiY.LaBanSua` (không có trong issue) phân biệt dòng gốc với dòng người duyệt sửa.
- **Giao diện**:
  - Màn hình **Gợi ý AI** (`/HeThong/GoiY`): lọc theo loại và trạng thái; trang chi tiết so dòng gốc với dòng đã sửa.
  - Thành phần dùng chung `DuyetGoiY` để nhóm khác nhúng vào phiếu: `@await Component.InvokeAsync("DuyetGoiY", new { loai = LoaiGoiY.G1, maPX = Model.MaPX })`.
- **Bản gợi ý giả** (chỉ Development và phải bật `CongCuThu:Bat=true`, mặc định tắt để demo không lẫn công cụ thử):
  - Nút "Tạo gợi ý mẫu" tạo G1 (và G2 nếu nhập mã phiếu nhập) từ dữ liệu mẫu chung, số liệu khớp công thức của báo cáo.
  - Handler mẫu ghi lại "thao tác" để xem duyệt sinh đúng thao tác; handler mẫu luôn nhường handler thật.
  - Nút "Giả lập AI lỗi" để xem đường lui.
  - Trang thử thành phần nhúng: `/HeThong/ThuNghiem/GoiY?loai=G1&maPX=1`.

## Các nhóm khác dùng thế nào

1. Tính gợi ý trong `GoiYAnToan.Chay`, rồi `IGoiYService.Tao(loai, thamChieu, chiTiet)`; mỗi dòng phải có lý do kèm số liệu căn cứ.
2. Đăng ký handler trong module của mình: `services.AddScoped<IGoiYHandler, HandlerG2>();`. Handler chỉ tạo chứng từ; thao tác chạm hàng thật (lấy, xếp, nhận) vẫn do thủ kho quét mã.
3. Nhúng `DuyetGoiY` vào màn hình phiếu.

## Giới hạn đã biết

- `MaPX`, `MaPC` chưa có khóa ngoại vì bảng `PhieuXuat`, `PhieuChuyen` chưa có trên `main`; thêm khi nhóm sở hữu có bảng.
- Bảng `GoiYAI` theo issue, chưa có các cột dữ liệu đầu vào, phiên bản thuật toán của bản báo cáo mới (Bảng 2.70); lý do và số liệu căn cứ nằm ở `ChiTietGoiY.LyDo`.
- Không kiểm "người lập không tự duyệt" cho gợi ý (gợi ý do hệ thống tạo, không có người lập).

## Kiểm thử

```
dotnet test --filter "FullyQualifiedName~NhatKyDinhKem"
dotnet test --filter " FullyQualifiedName~QuanLyKho.Tests.GoiY\n```
