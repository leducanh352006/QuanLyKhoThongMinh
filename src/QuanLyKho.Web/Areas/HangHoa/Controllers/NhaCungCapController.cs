using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.HangHoa.Models;
using QuanLyKho.Web.Areas.HangHoa.Services;
using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Areas.HangHoa.Controllers;

/// <summary>
/// Danh sách nhà cung cấp: thêm, sửa, ngừng dùng, khai báo mặt hàng cung cấp.
/// Nhà cung cấp ngừng dùng không chọn được ở phiếu nhập; phiếu nhập chỉ cho chọn mặt hàng nhà cung cấp đó cung cấp.
/// </summary>
[Area("HangHoa")]
[Authorize(Roles = VaiTroTen.QuanTriVien + "," + VaiTroTen.QuanLyKho)]
public class NhaCungCapController(INhaCungCapQuanLy nhaCungCap, INguoiDungHienTai hienTai, IAuditService audit, KhoDbContext? db = null) : Controller
{
    // Chưa cấu hình chuỗi kết nối thì KhoDbContext không có, báo lỗi rõ ràng thay vì lỗi khó hiểu.
    private KhoDbContext Db => db ?? throw new InvalidOperationException("Chưa cấu hình ConnectionStrings:KhoDb nên chưa khai báo được mặt hàng cung cấp.");

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Nhà cung cấp";
        ViewBag.SoMatHang = db is null ? new Dictionary<int, int>()
            : await db.NhaCungCapSanPham.GroupBy(x => x.MaNCC).ToDictionaryAsync(g => g.Key, g => g.Count(), ct);
        return View(await nhaCungCap.LayDanhSach(ct));
    }

    /// <summary>Các sản phẩm nhà cung cấp này cung cấp (đánh dấu chọn). Phiếu nhập chỉ cho chọn mặt hàng đã đánh dấu.</summary>
    [HttpGet]
    public async Task<IActionResult> MatHang(int id, CancellationToken ct)
    {
        var n = await nhaCungCap.Lay(id, ct);
        if (n is null) return NotFound();
        ViewData["Title"] = $"Mặt hàng cung cấp: {n.TenNCC}";
        ViewBag.NhaCungCap = n;
        ViewBag.DaChon = (await Db.NhaCungCapSanPham.Where(x => x.MaNCC == id).Select(x => x.MaSP).ToListAsync(ct)).ToHashSet();
        var sanPham = await Db.SanPham.Join(Db.DanhMuc, s => s.MaDM, d => d.MaDM, (s, d) => new { s.MaSP, s.TenSP, d.TenDM, s.DonViTinh })
            .OrderBy(x => x.TenDM).ThenBy(x => x.TenSP).ToListAsync(ct);
        return View(sanPham.Select(x => new SanPhamChon(x.MaSP, x.TenSP, x.TenDM, x.DonViTinh)).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MatHang(int id, int[]? maSP, CancellationToken ct)
    {
        var n = await nhaCungCap.Lay(id, ct);
        if (n is null) return NotFound();
        var chon = (maSP ?? []).Distinct().ToList();
        chon = await Db.SanPham.Where(s => chon.Contains(s.MaSP)).Select(s => s.MaSP).ToListAsync(ct);   // bỏ mã không có thật

        var cu = await Db.NhaCungCapSanPham.Where(x => x.MaNCC == id).ToListAsync(ct);
        Db.NhaCungCapSanPham.RemoveRange(cu.Where(x => !chon.Contains(x.MaSP)));
        Db.NhaCungCapSanPham.AddRange(chon.Where(m => cu.All(x => x.MaSP != m)).Select(m => new NhaCungCapSanPham { MaNCC = id, MaSP = m }));
        await Db.SaveChangesAsync(ct);

        await audit.Ghi(NguoiThucHien(), "Khai báo mặt hàng nhà cung cấp", chiTiet: $"{n.TenNCC}: {chon.Count} sản phẩm", ct: ct);
        TempData["ThongBao"] = $"Đã lưu: {n.TenNCC} cung cấp {chon.Count} sản phẩm.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Them()
    {
        ViewData["Title"] = "Thêm nhà cung cấp";
        return View(new NhaCungCapThemViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Them(NhaCungCapThemViewModel model, CancellationToken ct)
    {
        ViewData["Title"] = "Thêm nhà cung cấp";
        if (ModelState.IsValid)
        {
            var kq = await nhaCungCap.Them(new NhaCungCapMoi(model.TenNCC, model.SDT, model.DiaChi), NguoiThucHien(), ct);
            if (kq.ThanhCong)
            {
                TempData["ThongBao"] = kq.ThongBao;
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, kq.ThongBao ?? "Không thêm được nhà cung cấp.");
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Sua(int id, CancellationToken ct)
    {
        var n = await nhaCungCap.Lay(id, ct);
        if (n is null) return NotFound();
        ViewData["Title"] = "Sửa nhà cung cấp";
        return View(new NhaCungCapSuaViewModel { MaNCC = n.MaNCC, TenNCC = n.TenNCC, SDT = n.SDT, DiaChi = n.DiaChi });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Sua(NhaCungCapSuaViewModel model, CancellationToken ct)
    {
        ViewData["Title"] = "Sửa nhà cung cấp";
        if (ModelState.IsValid)
        {
            var kq = await nhaCungCap.Sua(model.MaNCC, new NhaCungCapSuaDoi(model.TenNCC, model.SDT, model.DiaChi), NguoiThucHien(), ct);
            if (kq.ThanhCong)
            {
                TempData["ThongBao"] = kq.ThongBao;
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, kq.ThongBao ?? "Không lưu được thay đổi.");
        }

        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Ngung(int id, CancellationToken ct) => DoiTrangThai(id, false, ct);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> MoLai(int id, CancellationToken ct) => DoiTrangThai(id, true, ct);

    private async Task<IActionResult> DoiTrangThai(int id, bool hoatDong, CancellationToken ct)
    {
        var kq = await nhaCungCap.DatTrangThai(id, hoatDong, NguoiThucHien(), ct);
        TempData[kq.ThanhCong ? "ThongBao" : "Loi"] = kq.ThongBao;
        return RedirectToAction(nameof(Index));
    }

    private int NguoiThucHien() => hienTai.Lay()?.MaND ?? throw new InvalidOperationException("Chưa đăng nhập.");
}

/// <summary>Một sản phẩm trong danh sách chọn mặt hàng cung cấp.</summary>
public sealed record SanPhamChon(int MaSP, string TenSP, string TenDM, string DonViTinh);
