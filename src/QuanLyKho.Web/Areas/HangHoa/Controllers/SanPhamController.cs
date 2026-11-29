using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using QuanLyKho.Web.Areas.HangHoa.Models;
using QuanLyKho.Web.Areas.HangHoa.Services;
using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Areas.HangHoa.Controllers;

/// <summary>Danh sách sản phẩm: thêm, sửa. Xem được cả Thủ kho; sửa đổi chỉ Quản trị viên, Quản lý kho.</summary>
[Area("HangHoa")]
[Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho + "," + VaiTroTen.ThuKho)]
public class SanPhamController(ISanPhamQuanLy sanPham, IDanhMucQuanLy danhMuc, INguoiDungHienTai hienTai, IAuditService audit, KhoDbContext? db = null) : Controller
{
    // Nhập từ file ghi thẳng vào SQL Server trong một giao dịch nên cần KhoDbContext; chưa cấu hình thì báo rõ.
    private NhapSanPhamService Nhap => new(db ?? throw new InvalidOperationException("Chưa cấu hình ConnectionStrings:KhoDb nên chưa nhập sản phẩm từ file được."), audit);

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Sản phẩm";
        return View(await sanPham.LayDanhSach(ct));
    }

    [Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
    [HttpGet]
    public async Task<IActionResult> Them(CancellationToken ct)
    {
        await NapDanhMuc(null, ct);
        ViewData["Title"] = "Thêm sản phẩm";
        return View(new SanPhamThemViewModel());
    }

    [Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Them(SanPhamThemViewModel model, CancellationToken ct)
    {
        ViewData["Title"] = "Thêm sản phẩm";
        if (ModelState.IsValid)
        {
            var kq = await sanPham.Them(new SanPhamMoi(model.TenSP, model.MaDM, model.DonViTinh, model.CoHanDung), NguoiThucHien(), ct);
            if (kq.ThanhCong)
            {
                TempData["ThongBao"] = kq.ThongBao;
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, kq.ThongBao ?? "Không thêm được sản phẩm.");
        }

        await NapDanhMuc(model.MaDM, ct);
        return View(model);
    }

    [Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
    [HttpGet]
    public async Task<IActionResult> Sua(int id, CancellationToken ct)
    {
        var sp = await sanPham.Lay(id, ct);
        if (sp is null) return NotFound();
        await NapDanhMuc(sp.MaDM, ct);
        ViewData["Title"] = "Sửa sản phẩm";
        return View(new SanPhamSuaViewModel { MaSP = sp.MaSP, TenSP = sp.TenSP, MaDM = sp.MaDM, DonViTinh = sp.DonViTinh, CoHanDung = sp.CoHanDung });
    }

    [Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Sua(SanPhamSuaViewModel model, CancellationToken ct)
    {
        ViewData["Title"] = "Sửa sản phẩm";
        if (ModelState.IsValid)
        {
            var kq = await sanPham.Sua(model.MaSP, new SanPhamSuaDoi(model.TenSP, model.MaDM, model.DonViTinh, model.CoHanDung), NguoiThucHien(), ct);
            if (kq.ThanhCong)
            {
                TempData["ThongBao"] = kq.ThongBao;
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, kq.ThongBao ?? "Không lưu được thay đổi.");
        }

        await NapDanhMuc(model.MaDM, ct);
        return View(model);
    }

    // ---- Nhập nhiều sản phẩm từ file (CSV lưu từ Excel) hoặc bảng dán từ Excel ----

    [Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
    [HttpGet]
    public IActionResult NhapFile()
    {
        ViewData["Title"] = "Nhập sản phẩm từ file";
        return View();
    }

    [Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
    [HttpGet]
    public IActionResult FileMau() => File(NhapSanPhamService.FileMau(), "text/csv", "mau-nhap-san-pham.csv");

    /// <summary>
    /// Bước 1 (ghi = false): đọc file hoặc bảng dán, kiểm tra từng dòng và hiện kết quả, chưa ghi gì.
    /// Bước 2 (ghi = true): gửi lại đúng nội dung đó, máy chủ kiểm tra lại rồi ghi tất cả trong một giao dịch.
    /// </summary>
    [Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> NhapFile(IFormFile? tep, string? vanBan, bool ghi, CancellationToken ct)
    {
        ViewData["Title"] = "Nhập sản phẩm từ file";
        if (tep is { Length: > 0 })
        {
            if (tep.Length > 2_000_000) { ViewData["Loi"] = "File lớn quá 2 MB. Hãy chia nhỏ file."; return View(); }
            try
            {
                using var doc = new StreamReader(tep.OpenReadStream(), new System.Text.UTF8Encoding(false, throwOnInvalidBytes: true));
                vanBan = await doc.ReadToEndAsync(ct);
            }
            catch (System.Text.DecoderFallbackException)
            {
                ViewData["Loi"] = "File không ở dạng UTF-8 nên tiếng Việt sẽ bị lỗi. Trong Excel chọn File → Lưu thành → \"CSV UTF-8 (phân tách bằng dấu phẩy)\", hoặc copy các ô trong Excel rồi dán vào ô bên dưới.";
                return View();
            }
        }
        if (string.IsNullOrWhiteSpace(vanBan)) { ViewData["Loi"] = "Chọn file CSV hoặc dán bảng từ Excel vào ô bên dưới."; return View(); }

        var kq = ghi ? await Nhap.Ghi(vanBan, NguoiThucHien(), ct) : await Nhap.KiemTra(vanBan, ct);
        if (kq.DaGhi)
        {
            var boQua = kq.Dong.Count(d => d.BoQua);
            TempData["ThongBao"] = $"Đã nhập {kq.SoBienTheDaThem} mặt hàng ({kq.SoSanPhamMoi} sản phẩm mới" +
                (kq.DanhMucMoi.Count > 0 ? $", {kq.DanhMucMoi.Count} danh mục mới" : "") + ")" +
                (boQua > 0 ? $"; bỏ qua {boQua} dòng có mã vạch đã có." : ".");
            return RedirectToAction(nameof(Index));
        }
        ViewBag.KetQua = kq;
        ViewBag.VanBan = vanBan;
        return View();
    }

    private int NguoiThucHien() => hienTai.Lay()?.MaND ?? throw new InvalidOperationException("Chưa đăng nhập.");

    private async Task NapDanhMuc(int? chon, CancellationToken ct)
        => ViewData["DanhMuc"] = new SelectList(await danhMuc.LayDanhSach(ct), "MaDM", "TenDM", chon);
}
