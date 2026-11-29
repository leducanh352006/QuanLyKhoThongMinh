# Kịch bản thuyết trình và demo: Quản lý kho thông minh

Thời lượng gợi ý: 15 phút (1' mở đầu, 2' bài toán, 2' kiến trúc, 8' demo, 2' đánh giá và hạn chế). Mỗi mục có **NÓI** (đọc to) và **LÀM** (thao tác trên màn hình).

## 0. Chuẩn bị trước giờ trình bày

1. SQL Server Express phải đang chạy (dịch vụ `MSSQL$SQLEXPRESS`). Chạy ứng dụng:

   ```powershell
   dotnet run --project src/QuanLyKho.Web --launch-profile http
   ```

   Mở `http://localhost:5141` bằng Chrome toàn màn hình (cửa sổ hẹp sẽ ra giao diện điện thoại).
2. Mật khẩu 4 tài khoản (`quantri`, `quanlykho`, `thukho`, `nhanvienbh`) là giá trị `Auth:SeedPassword` trong User Secrets: `dotnet user-secrets list --project src/QuanLyKho.Web`. Mở sẵn 3 cửa sổ ẩn danh, mỗi cửa sổ một vai trò (quản lý kho, thủ kho, nhân viên bán hàng) để khỏi đăng xuất đăng nhập giữa chừng.
3. **Demo trên CSDL thật `QuanLyKho`** (SQL Server Express). Không tạo CSDL khác: lỗi của dữ liệu thật phải lộ ra ở đây. Trước khi demo, mở `/HeThong/LichSuTon/DoiChieu` để chắc "Khớp". CSDL này còn dữ liệu thử cũ (kho "Kho demo T4-3", "Shoppe Express", biến thể "Size S, đỏ", phiếu NK000059). Trang Sơ đồ vị trí mặc định mở kho đầu danh sách (kho demo trống), nên luôn chọn **Kho tổng** trước. Ứng dụng khởi động khoảng 1 phút (migrate + nạp dữ liệu mẫu), nên bật trước giờ trình bày.
4. **Tồn trên CSDL thật đã đổi sau buổi tập dượt 29/11/2026** (xem mục 5, phần "Kết quả trên CSDL thật"). Các con số trong ví dụ báo cáo mục 3.4 (30 kem, hạn còn ≥ 200 ngày) **không lặp lại được nữa**, vì lô `LO-2610-003` chỉ còn 6. Khi demo lại, dùng số nhỏ hơn: ví dụ xuất 10 kem với hạn còn ≥ 200 ngày. Theo quy tắc FEFO, G1 dự kiến lấy 6 từ lô `LO-2610-003` (hạn 30/09/2027) rồi 4 từ lô `LO-NK000136-01` (hạn 15/01/2028); trường hợp này chưa chạy thử, nên bấm thử một lần. Không có nút reset tồn.
5. Số liệu demo tính theo ngày hôm nay của máy (29/11/2026 khi viết). Lô kem hạn 31/03/2027 còn khoảng 120 ngày, nên ví dụ "hạn còn tối thiểu 200 ngày" chỉ ra đúng kết quả nếu ngày máy gần ngày này.
6. Chép sẵn vào Notepad các mã để gõ thay cho máy quét (gõ xong nhấn Enter): ô `O-K1-A1-02`, ô `O-K1-A2-01`, lô `LO-2610-003`, mã vạch kem `8930000000035`, mã vạch tai nghe `8930000000042`, ô Kho quầy `O-K2-A1-02`. Mã lô của hàng nhập mới có dạng `LO-<số phiếu>-<số dòng>` (ví dụ `LO-NK000002-01`), đọc từ tem in hoặc từ màn hình kiểm tra.
7. Các nút "Xác nhận phiếu", v.v. hiện hộp thoại confirm của trình duyệt: nhớ bấm OK, và báo người xem rằng đó là bước xác nhận có chủ ý. Khi chạy thử qua công cụ tự động, hộp thoại này làm cú bấm tưởng như "không ăn".
## 1. Mở đầu (1 phút)

**NÓI:** Đề tài là web quản lý kho cho doanh nghiệp bán lẻ 2 đến 3 kho. Ba chữ đóng khung: **ghi đúng** (tồn luôn khớp sổ, không âm), **quét mã** (quét sai thì chặn), **gợi ý có giải thích** (AI đề xuất lấy hàng ở đâu, xếp hàng vào đâu; người duyệt mới có hiệu lực). Có 4 nghiệp vụ: nhập, xuất, kiểm kê, chuyển kho; 4 vai trò: quản trị, quản lý kho, thủ kho, nhân viên bán hàng.

## 2. Bài toán và tính năng (2 phút)

| Nhóm | Tính năng chính |
|---|---|
| Nhập kho | Lập phiếu, xác nhận, tiếp nhận và kiểm tra (số thực nhận, số đạt, hạn dùng), sinh lô có mã vạch riêng, in tem Code 128, sắp xếp vào ô (gợi ý G2), tra cứu tồn, báo cáo nhập-xuất-tồn |
| Xuất kho | Phiếu xuất (Khác, Hủy hàng, Trả lại hàng mua), gợi ý G1, duyệt và giữ chỗ, lấy hàng quét mã, đối chiếu, xác nhận xuất |
| Kiểm kê | Phiếu kiểm, khóa ô, chụp số hệ thống, đếm quét mã, phân loại chênh lệch, ghi nhận phát sinh |
| Chuyển kho | Tuyến và chi phí, định mức kho, lập-duyệt-xuất-nhận phiếu chuyển, xử lý nhận thiếu |
| Hệ thống | Đăng nhập, phân quyền theo vai trò và loại chứng từ, kho và cây vị trí 7 cấp, sơ đồ sức chứa, sổ biến động tồn, nhật ký thao tác, đính kèm tệp |
| AI | G1 chọn lô, ô để lấy (FEFO, FIFO, hạn còn tối thiểu, ít điểm dừng); G2 chọn ô xếp (điểm S = 0,5 vị trí hợp tốc độ bán ABC + 0,3 cạnh hàng cùng loại + 0,2 độ lấp đầy; tránh trộn hạn) |

## 3. Kiến trúc (2 phút)

ASP.NET Core MVC (.NET 10) + EF Core + SQL Server, 29 bảng, 69 khóa ngoại, 68 ràng buộc CHECK. Năm Area (HeThong, NhapKho, XuatKho, HangHoa, DieuChuyen), các Area gọi nhau qua interface trong `Contracts/`. **Điểm đáng nói nhất:** mọi thay đổi tồn đi qua một dịch vụ duy nhất `IStockService` (`Areas/HeThong/Services/StockService.cs`): chạy trong giao dịch, khóa lạc quan bằng rowversion (`PhienBan`), thử lại tối đa 5 lần, gọi lại không ghi hai lần, và mỗi lần đổi tồn có đúng một dòng trong sổ `BienDongTon`. Không ai ghi thẳng vào `TonKho`.

## 4. Luồng nghiệp vụ (nói khi chuyển từng phần demo)

```
NHẬP   Nháp → Đã xác nhận → Đã kiểm tra (tạo lô, tồn vào ô tiếp nhận)
            → [G2 gợi ý ô] → thủ kho duyệt → lệnh xếp → quét ô + lô → Hoàn tất
XUẤT   Nháp → [G1 gợi ý lô, ô] → quản lý kho duyệt (giữ chỗ) → Đang lấy hàng (quét ô, lô, hàng)
            → Đã đối chiếu → xác nhận xuất (trừ tồn, nhả giữ chỗ) → Hoàn tất
CHUYỂN Nháp → Đã duyệt (giữ chỗ kho đi) → Đang vận chuyển (quét xuất)
            → quét nhận ở kho đến → Đã nhận / Nhận một phần (xử lý chênh lệch)
KIỂM   Tạo phiếu (khóa ô, chụp số hệ thống) → đếm quét mã → chênh lệch → ghi nhận phát sinh
            → (CHƯA LÀM) duyệt, xử lý, mở khóa, hoàn tất
```

Quy tắc xuyên suốt để nhắc: hàng mới về nằm ở ô tiếp nhận, chưa xếp thì không xuất được; giữ chỗ tách khỏi tồn thực (khả dụng = tồn trừ giữ); người lập phiếu không tự duyệt; gợi ý chỉ có hiệu lực khi người duyệt.

## 5. Demo (8 phút) theo thứ tự nên làm

Tất cả dùng **Kho tổng** để ra đúng số liệu của báo cáo mục 3.4. Mọi mục 5.1 đến 5.8 đã được chạy thử thật ngày 29/11/2026, kể cả các tình huống lỗi (quét sai, vượt tồn, tự duyệt, nhận thiếu, phân loại phát sinh, mở khóa ô); số liệu G1 và G2 khớp báo cáo. Chỉ còn hoàn tất phiếu kiểm là chưa chạy được, vì chức năng này chưa làm.

**Kết quả trên CSDL thật `QuanLyKho` (29/11/2026).** Trước khi chạy: đối chiếu sổ cái "Khớp". Đã chạy trọn: NK000136 (10 kem, G2 chọn A2-01, S = 0,43) → Hoàn tất; XK000111 (30 kem, G1 chọn lô `LO-2610-003` ô A1-02, ngày nhập 28/10/2026 lấy từ sổ cái) → Hoàn tất; CK000001 (10 tai nghe Kho tổng → Kho quầy, 200.000 ₫, nhận 8, trả 2 về kho đi) → Đã nhận; KK000008 (Kho quầy, một phần, hệ thống 13, đếm 12, phân loại hư hỏng) → Đang kiểm, ô đã mở khóa tay. Chặn đúng: lưu phiếu xuất 100 tai nghe (*"còn 60"*), quét sai ô khi xếp, gửi thẳng lệnh tự duyệt phiếu chuyển (*"Bạn không thể tự duyệt phiếu chuyển do chính mình lập hoặc đếm."*, máy chủ chặn chứ không chỉ ẩn nút). Sau khi chạy: đối chiếu sổ cái vẫn "Khớp", log máy chủ không có lỗi, không còn ô nào bị khóa. Tồn hiện tại:

| Kho, ô | Hàng, lô | Tồn |
|---|---|---|
| Kho tổng, A1-01 | Kem `LO-2609-001` (hạn 31/03/2027) | 24 |
| Kho tổng, A1-02 | Kem `LO-2610-003` (hạn 30/09/2027) | 6 |
| Kho tổng, A2-01 | Kem `LO-NK000136-01` (hạn 15/01/2028) | 10 |
| Kho tổng, A2-01 | Tai nghe `LO-2610-004` | 52 |
| Kho tổng, A2-01 | Tai nghe `LO-NK000137-01` | 1 (NK000137, thử quét ô/lô ở trang Sắp xếp, 29/11/2026) |
| Kho quầy, A1-02 | Tai nghe `LO-2610-004` | 13 (đếm thực tế 12, chênh lệch chưa duyệt vì T3-7 chưa làm) |

Áo thun không đổi so với dữ liệu mẫu.

**Bổ sung sau tập dượt (29/11/2026), đã chạy thử trên CSDL thật:**
- *Sắp xếp vào ô* có khung quét chung (máy quét hoặc camera điện thoại): quét mã ô để chọn lệnh, quét mã lô đúng là tự xác nhận. Quét lô trước, quét ô lạ hay sai lô đều báo đỏ và không ghi gì. Đang quét bằng camera thì sau khi trang tải lại camera tự bật lại. NK000137 (1 tai nghe) đi trọn luồng này.
- *Phiếu nhập* chỉ hiện mặt hàng của nhà cung cấp đã chọn (khai báo ở Nhà cung cấp → Mặt hàng). Chọn Điện tử Thành Đạt chỉ còn tai nghe; gửi thẳng phiếu có áo thun bị máy chủ từ chối: *"Nhà cung cấp Công ty TNHH Điện tử Thành Đạt không cung cấp: Áo thun cổ tròn (Size M, trắng)…"*.
- *Sản phẩm → Nhập nhiều từ file Excel*: tải file mẫu, điền hoặc dán bảng từ Excel, bấm Kiểm tra để xem từng dòng đúng sai, rồi mới nhập. Còn một dòng sai thì không ghi gì; mã vạch đã có thì bỏ qua; danh mục chưa có thì tạo; cột Nhà cung cấp nối luôn sản phẩm với nhà cung cấp để phiếu nhập lọc đúng.
- *Lý do của gợi ý AI* (G1 lấy hàng, G2 xếp ô) viết lại bằng lời thường, không còn ký hiệu "Điểm S", "FEFO", "heuristic". Gợi ý tạo trước đó vẫn giữ câu cũ vì lý do được lưu cùng gợi ý.
- *Phiếu xuất* loại Khác bắt buộc ghi **nơi nhận**; loại Trả lại hàng mua tự ghi nhà cung cấp của phiếu nhập gốc; danh sách phiếu xuất lọc được theo nơi nhận.

### 5.1 Phân quyền và menu theo vai trò (30 giây) ✔
**LÀM:** Đăng nhập `quanlykho`, chỉ trang chủ (5 nhóm menu). Mở cửa sổ `nhanvienbh`: chỉ thấy Xuất kho. **NÓI:** Menu chỉ ẩn hiện; quyền được kiểm ở máy chủ bằng `[CanQuyen]`, gõ thẳng URL cũng bị chặn. Quản trị xem tiếp `/HeThong/PhanQuyen` (ma trận Xem, Thêm, Sửa, Xóa, Duyệt).

### 5.2 Sơ đồ vị trí và sức chứa (1 phút)
**LÀM:** `/HeThong/ViTri`, chọn **Kho tổng**. Ở ô "Kiểm tra nhanh hàng vừa ô" chọn Tai nghe Bluetooth, số lượng 25, bấm Kiểm tra; sau đó thử 20. **NÓI:** Ô A2-01 (60×40×40 cm, 20 kg) đã có 60 tai nghe nên chỉ còn nhận thêm 20 cái, vì giới hạn khối lượng chứ không phải thể tích. Hệ thống kiểm cả hai.

### 5.3 Nhập kho và gợi ý G2 (2 phút)
**LÀM (thủ kho):**
1. `/NhapKho/PhieuNhap` → Tạo phiếu nhập: Kho tổng, Công ty CP Mỹ phẩm Hương Việt, Kem chống nắng SPF50 số lượng 10 → Lưu phiếu nháp → **Xác nhận phiếu** (bấm OK ở hộp thoại).
2. Có thể mở **In tem mã** (tem Code 128 gồm mã vạch kem và mã lô `LO-NK000002-01`). Rồi vào **Kiểm tra hàng nhập**: quét mã vạch `8930000000035` **và** mã lô `LO-NK000002-01` (thiếu một trong hai thì hệ thống báo "chưa quét đủ mã vạch và mã lô"), nhập thực nhận 10, đạt 10, hạn dùng 15/01/2028 → Lưu kết quả kiểm tra. Phiếu thành **Đã kiểm tra**; hàng nằm ở ô Tiếp nhận, chưa tính vào tồn khả dụng.
3. **Sắp xếp vào ô** → "Gợi ý ô để xếp hàng". Kết quả thật: ô **A2-01**, mức phù hợp 43/100. Cột "Vì sao hệ thống đề xuất" viết bằng lời thường: hàng bán chậm nên để ô xa, nhường ô gần cho hàng bán chạy; đã bỏ qua 2 ô đang chứa lô khác hạn dùng; trước khi xếp ô còn 31.200 cm³ và 5 kg. (Điểm vẫn tính theo công thức 0,5 × hợp tốc độ bán + 0,3 × cạnh hàng cùng loại + 0,2 × lấp đầy, chỉ đổi cách diễn đạt.)
4. Bấm **Duyệt** (thủ kho được duyệt G2). Hệ thống **tự lập lệnh xếp** (Chờ xác nhận), không cần bấm "Lập lệnh xếp". Ở dòng lệnh: thử quét sai ô `O-K1-A1-01` → bị chặn với thông báo *"Quét sai ô: lệnh này xếp vào ô Ô A2-01. Chưa ghi nhận gì."*; rồi nhập đúng ô `O-K1-A2-01` và mã lô → **Xác nhận** → "Đã xếp 10 hàng vào ô A2-01… Phiếu NK000002 đã hoàn tất."

**NÓI:** A1-01 và A1-02 bị loại vì đang chứa hai lô kem khác hạn (tránh trộn hạn, để lấy hàng FEFO không nhầm lô). Kem không bán trong 30 ngày nên thuộc nhóm C, được đẩy ra ô xa nhường ô gần cho hàng bán chạy. Mỗi dòng gợi ý có lý do kèm số liệu. Nếu cố xếp quá sức chứa, hệ thống từ chối và nói thiếu thể tích hay khối lượng.

### 5.4 Xuất kho và gợi ý G1 (3 phút, phần trọng tâm)
**LÀM:**
1. `nhanvienbh`: Phiếu xuất → Tạo: loại Khác, Kho tổng, Kem chống nắng 30 → Lưu nháp. ✔
2. `quanlykho` mở phiếu: ô "Hạn còn ít nhất" gõ 200 → "Gợi ý lô, ô để lấy hàng". ✔ Kết quả: lô `LO-2610-003` (hạn 30/09/2027), ô `O-K1-A1-02`, 30 tuýp, lý do ghi FEFO, ngày nhập, số khả dụng của ô, và "hạn còn ít nhất 200 ngày". Lô `LO-2609-001` hạn 31/03/2027 bị loại vì chỉ còn khoảng 120 ngày.
3. Bấm **Duyệt** gợi ý → phiếu Đã duyệt, hàng được giữ chỗ. ✔ Xem `/NhapKho/TraCuu`: lô `LO-2610-003` ở A1-02 tồn 36, **giữ 30, khả dụng 6**. Chỉ **quản lý kho hoặc quản trị** duyệt được G1 (thủ kho không), và phải là người khác với người lập phiếu.
4. `thukho`: **Lấy hàng** → mở phiếu, quét theo đúng thứ tự ô `O-K1-A1-02`, lô `LO-2610-003`, mã vạch `8930000000035`; mỗi mã đúng thì chip chuyển xanh ("Đã quét ô/lô/mã vạch"), số lượng thực lấy mặc định 30 → Xác nhận. Quét sai mã (ví dụ ô `O-K1-A1-01`) thì chip không chuyển xanh và không ghi gì. ✔
5. **Đối chiếu** (khớp 30/30) → nút "Đối chiếu, chuyển bước xác nhận xuất" → **Xác nhận xuất** → Hoàn tất. ✔ Xem lại Tra cứu tồn: lô `LO-2610-003` còn **6**, giữ 0; tổng Kho tổng giảm đúng 30.

**Hai khoảnh khắc đáng diễn:**
- ✔ Nếu `quanlykho` vừa lập vừa duyệt thì hệ thống báo *"Bạn không thể tự duyệt phiếu xuất do chính mình lập hoặc đếm."* Nên cố tình làm thử một lần để chứng minh tách quyền.
- ✔ `nhanvienbh` lập phiếu Tai nghe 100 cái ở Kho tổng: hệ thống chặn **ngay khi lưu nháp**, không đợi tới lúc duyệt, với thông báo *"Tai nghe Bluetooth (Màu đen): vượt tồn khả dụng trong kho (còn 60)."* (con số là tồn khả dụng lúc đó). Lúc duyệt hệ thống vẫn kiểm lại và giữ chỗ trong một giao dịch, phòng khi tồn đổi giữa lúc lưu và lúc duyệt (QT-X2). Thiếu chọn mặt hàng thì báo *"Chọn mặt hàng cho mỗi dòng."*

### 5.5 Sổ cái và đối chiếu (30 giây)
**LÀM:** `/HeThong/LichSuTon`: thấy các dòng Nhận hàng, Sắp xếp, Xuất kho, mỗi dòng có chứng từ và người thực hiện. Bấm "Đối chiếu sổ cái với tồn kho". **NÓI:** Sổ chỉ thêm, không sửa; tổng sổ luôn bằng tồn hiện tại, nên truy vết được mọi con số.

### 5.6 Chuyển kho (1 phút, nếu còn giờ)
**LÀM:** `/DieuChuyen/TuyenVanChuyen` (tuyến Kho tổng → Kho quầy: 5.000 đ mỗi đơn vị + 150.000 đ mỗi chuyến) và `/DieuChuyen/DinhMucKho` (tai nghe ở Kho quầy chỉ còn 5, dưới định mức 10). Rồi chạy một phiếu bổ sung hàng:
1. `quantri` (hoặc `quanlykho`): Phiếu chuyển kho → Lập: tuyến "Kho tổng → Kho quầy cửa hàng", hàng "Tai nghe Bluetooth · lô LO-2610-004 · Ô A2-01 · còn 60", xếp vào "Ô A1-02" (Kho quầy), số lượng 20 → Lưu phiếu nháp. Trang hiện dòng *"Bạn là người lập phiếu này nên không tự duyệt được"* (thủ kho không có quyền lập hay duyệt chuyển kho).
2. Người khác (`quanlykho`) mở phiếu → **Duyệt và giữ hàng**. Chi phí hiện đúng **250.000 ₫** (150.000 + 5.000 × 20).
3. `thukho`: **Xuất hàng (quét mã)** → quét ô `O-K1-A2-01`, lô `LO-2610-004`, mã vạch `8930000000042` → Xác nhận xuất (phiếu Đang vận chuyển, hàng không thuộc kho nào).
4. `thukho`: **Nhận hàng** → quét ô `O-K2-A1-02`, lô `LO-2610-004`, số thực nhận 20 → Xác nhận nhận. Phiếu **Đã nhận**; tồn tai nghe: Kho tổng 60 → 40, Kho quầy 5 → 25. ✔

Ở bước 1, chỉ vào dòng "Chi phí ước tính" (250.000 ₫) ngay khi nhập số lượng: chi phí tính lại theo từng thay đổi. Lưu ý ô đang khóa kiểm kê không hiện trong danh sách "Xếp vào ô". Nút "Xác nhận xuất" chỉ bấm được khi đã quét đủ ô, lô và mã vạch của mọi dòng.

**Tình huống nhận thiếu (đã chạy thử, nếu còn giờ):** lập thêm một phiếu 10 tai nghe, duyệt, xuất như trên. Ở bước Nhận, sửa số thực nhận thành 8: ô "Lý do lệch" hiện ra và bắt buộc (ví dụ "2 hộp móp khi vận chuyển"). Phiếu chuyển sang **Nhận một phần**, cột Chênh lệch ghi "Thiếu 2" kèm lý do. Thủ kho chỉ thấy dòng *"Chỉ quản lý kho được xử lý chênh lệch."* `quanlykho` mở phiếu, chọn **Nhập tại kho đến** hoặc **Trả về kho đi**, ghi nguyên nhân rồi lưu. Ví dụ chọn trả về: *"Đã trả 2 của lô LO-2610-004 về Ô A2-01 (kho đi)."* Phiếu thành Đã nhận. Đối chiếu sổ cái sau đó vẫn "Khớp".

### 5.7 Kiểm kê (cuối cùng, 30 giây) ⚠
**LÀM (thủ kho cũng tạo được phiếu kiểm):**
1. `/HangHoa/PhieuKiem/Tao`: Kho quầy cửa hàng, loại **Một phần** (không chọn Toàn bộ), tích mặt hàng Tai nghe, thêm người tham gia "Thủ kho (mẫu)" → Tạo phiếu và bắt đầu kiểm. ✔ Phiếu **Đang kiểm**; ô bị khóa; bảng "Số hệ thống tại thời điểm bắt đầu kiểm" cho Ô A1-02, lô LO-2610-004 = 25 (đã gồm 20 cái vừa chuyển đến).
2. **Kiểm đếm**: quét ô `O-K2-A1-02`, lô `LO-2610-004`, số thực tế 24 → Ghi số đếm. ✔ Báo *"hệ thống 25, thực tế 24, thiếu 1"*, dòng vào tab Thiếu, xử lý "Chờ duyệt".
3. **Ghi nhận phát sinh** → "Phân loại": chọn loại (Thiếu hoặc thừa, Hư hỏng hoặc hết hạn, Sai vị trí, Sai mã hàng) và nguyên nhân. Trước khi phân loại, hệ thống báo "Chưa duyệt được: còn 1 / 1 dòng lệch chưa phân loại". ✔ Chọn "Hư hỏng hoặc hết hạn", nguyên nhân "Hộp móp, đã tách khỏi kệ" → *"Đã phân loại hết… phiếu đủ điều kiện sang bước duyệt."* Bước duyệt chưa có trên giao diện.
4. ✔ `quanlykho` vào Sơ đồ vị trí Kho quầy → **Mở khóa kiểm kê** → *"Đã mở khóa ô 'Ô A1-02'."* Ô xuất hiện lại trong danh sách xếp hàng của phiếu chuyển. Phiếu kiểm vẫn ở trạng thái "Đang kiểm", vì mở khóa tay không gắn với phiếu.

**Cảnh báo:** trên giao diện không có nút Hoàn tất phiếu nên ô **không tự mở khóa**. Muốn mở: `quanlykho` hoặc `quantri` vào `/HeThong/ViTri`, chọn kho, bấm **"Mở khóa kiểm kê"** ở ô đang khóa (thủ kho không thấy nút này, và bị chặn ở máy chủ). Ô khóa không nhập, xuất, chuyển được, nên **để mục này làm sau cùng**. **NÓI:** Hệ thống làm đến bước ghi nhận phát sinh; duyệt phát sinh và hoàn tất là phần còn dang dở, ghi rõ trong báo cáo.

### 5.8 Gợi ý có đo hiệu quả (15 giây)
**LÀM:** `/HeThong/GoiY/HieuQua`. **NÓI:** Hệ thống đếm tỷ lệ gợi ý được giữ nguyên, bị sửa, bị từ chối; đó là căn cứ chỉnh trọng số 0,5, 0,3, 0,2 khi có dữ liệu thật.

## 6. Đánh giá: xử lý tốt hay chưa

**Tốt (có bằng chứng):**
- Toàn vẹn tồn: giao dịch, rowversion, thử lại, không ghi hai lần, sổ cái, ràng buộc CHECK ngay trong CSDL. Hai người duyệt cùng lúc không giữ trùng hàng.
- Kiểm thử: `dotnet test` ngày 29/11/2026 cho 603 bài đạt, 124 bài bỏ qua (cần SQL Server, bật bằng biến `QLK_TEST_DB`), 0 bài hỏng; báo cáo ghi 727/727 khi có CSDL. CI trên GitHub chạy mỗi pull request.
- Chặn đúng chỗ: quét sai, vượt tồn, vượt sức chứa, ô khóa, người lập tự duyệt, thiếu lý do khi lệch số.
- AI giải thích được và không tự quyết: có lý do bằng số, người duyệt hoặc sửa hoặc từ chối, gợi ý lỗi thì vẫn làm tay.

**Chưa tốt (nên nói trước khi bị hỏi):**
1. Kiểm kê dừng ở bước ghi nhận phát sinh (T3-7, T3-8): chưa duyệt, chưa sinh phiếu Thừa/Thiếu từ giao diện, chưa tự mở khóa ô. Mở khóa tay ở Sơ đồ vị trí không đổi trạng thái phiếu kiểm, nên phiếu "Đang kiểm" có thể nằm cạnh ô đã mở khóa.
2. AI là heuristic, không phải học máy; G3 (nhập bổ sung) và G4 (luân chuyển tối ưu) đã bỏ khỏi phạm vi. Trọng số G2 chưa tinh chỉnh trên dữ liệu thật; "độ gần" tính theo cây vị trí chứ không theo đường đi thật.
3. Kiểm sức chứa theo tổng thể tích là xấp xỉ, không mô phỏng cách xếp hàng.
4. Không có giá, đơn mua, giá trị tồn, kế toán, đồng bộ sàn. Nhân viên bán hàng chưa xem được tồn khả dụng; phiếu đã duyệt chưa có hạn giữ hàng; chưa cảnh báo lô sắp hết hạn.
5. Khảo sát người dùng là giả định (báo cáo đã ghi rõ). Phân hệ chuyển kho do nhóm trưởng làm bổ sung khi đóng dự án.
6. Việc kỹ thuật nhỏ: khi build có cảnh báo bảo mật NuGet NU1902/NU1903 cho gói `System.Security.Cryptography.Pkcs` 9.0.4; nên nâng phiên bản.
7. Lỗi hiển thị đã sửa sau khi tập dượt: dòng "Chi phí ước tính" ở phiếu chuyển Nháp từng hiện `NaN ₫` vì máy chủ in số thập phân bằng dấu phẩy (`5000,00`) mà JavaScript không đọc được. Đã sửa bằng cách in số theo `CultureInfo.InvariantCulture` trong `Areas/DieuChuyen/Views/PhieuChuyen/Form.cshtml`. Bài học: số đưa sang JavaScript phải in theo định dạng không phụ thuộc ngôn ngữ máy.

## 7. Câu hỏi thường gặp và cách trả lời

| Câu hỏi | Trả lời ngắn |
|---|---|
| Sao không dùng học máy? | Hệ thống mới, chưa có lịch sử nhập xuất để huấn luyện; quyết định trong kho phải giải thích được. Trang Hiệu quả gợi ý đang thu dữ liệu để chuyển sang học máy sau. |
| Hai người cùng duyệt cùng một lô hàng? | Duyệt chạy trong một giao dịch; dòng tồn có rowversion nên người đến sau bị từ chối hoặc thử lại với số mới. Có kiểm thử đa luồng. |
| Ai sửa được tồn? | Không ai. Chỉ `IStockService` ghi, mỗi lần ghi một dòng sổ biến động. |
| Gợi ý sai thì sao? | Sửa rồi duyệt hoặc từ chối; dòng gốc của AI vẫn lưu để đo tỷ lệ sửa. |
| Phần nào chưa xong? | Duyệt và hoàn tất phiếu kiểm (T3-7, T3-8), G3, G4. Có trong mục 4.2 của báo cáo. |
| Chạy ở đâu? | Máy cục bộ, bản đóng gói qua GitHub Releases, hoặc GitHub Codespaces (xem README). |
