using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Infrastructure.QuyTrinh;

/// <summary>Dữ liệu cho thanh bước: quy trình, mã phiếu và cách hiện bước tiếp.</summary>
public sealed record BuocPhieuViewModel(QuyTrinhKetQua QuyTrinh, int MaPhieu, bool TiepONgayTrangNay, bool DuocLamTiep);

/// <summary>
/// Thanh bước trên đầu mỗi màn hình của một phiếu: phiếu đang ở bước nào, bước tiếp là gì, và một nút đi thẳng tới màn hình làm bước tiếp
/// (người xem không làm được bước đó thì hiện "Đang chờ ..."). Chỉ đọc trạng thái phiếu. Dùng trong view:
/// <c>@await Component.InvokeAsync("BuocPhieu", new { loai = "XK", id = Model.MaPX })</c> với loai là NK, XK hoặc CK.
/// </summary>
public sealed class BuocPhieuViewComponent(DuocLam duocLam, KhoDbContext? db = null) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string loai, int id)
    {
        if (db is null || id <= 0) return Content("");
        var ct = HttpContext.RequestAborted;

        QuyTrinhKetQua? qt = null;
        switch (loai)
        {
            case "NK":
                var tn = await db.PhieuNhap.Where(p => p.MaPN == id).Select(p => p.TrangThai).FirstOrDefaultAsync(ct);
                if (tn is not null) qt = QuyTrinhPhieu.Nhap(tn);
                break;
            case "XK":
                var tx = await db.PhieuXuat.Where(p => p.MaPX == id).Select(p => p.TrangThai).FirstOrDefaultAsync(ct);
                if (tx is not null)
                {
                    var conDong = await (from l in db.LayHang
                                         join c in db.ChiTietPhieuXuat on l.MaCTX equals c.MaCTX
                                         where c.MaPX == id && l.SLThucLay == null
                                         select l.MaLH).AnyAsync(ct);
                    qt = QuyTrinhPhieu.Xuat(tx, conDong);
                }
                break;
            case "CK":
                var tc = await db.PhieuChuyen.Where(p => p.MaPC == id).Select(p => p.TrangThai).FirstOrDefaultAsync(ct);
                if (tc is not null) qt = QuyTrinhPhieu.Chuyen(tc);
                break;
        }
        if (qt is null) return Content("");

        var tiep = qt.Tiep;
        var ngayTrangNay = tiep is not null
            && string.Equals(RouteData.Values["controller"] as string, tiep.Controller, StringComparison.OrdinalIgnoreCase)
            && string.Equals(RouteData.Values["action"] as string, tiep.Action, StringComparison.OrdinalIgnoreCase);
        var duocLamTiep = tiep is not null && await duocLam.Hoi(tiep.Area, tiep.Controller, tiep.Loai, tiep.Quyen, ct);
        return View(new BuocPhieuViewModel(qt, id, ngayTrangNay, duocLamTiep));
    }
}
