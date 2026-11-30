using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.HeThong.Models;
using QuanLyKho.Web.Areas.XuatKho.Models;
using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Areas.XuatKho.Services;

/// <summary>
/// Tính phân bổ FEFO/FIFO và dựng đề xuất gợi ý G1 "lấy hàng từ lô, ô nào" (việc T2-2, issue #22) cho phiếu xuất loại Khác,
/// Hủy hàng. Tách khỏi PhieuXuatController để kiểm thử trực tiếp (xem GoiYG1ServiceTests) và dùng chung ở hai nơi: TaoGoiY
/// (dựng đề xuất cho khung gợi ý AI) và Duyet (đường làm tay trực tiếp, không qua gợi ý, mục 1.2.4).
/// </summary>
public interface IGoiYG1Service
{
    /// <summary>
    /// Phân bổ (MaCTX, MaLo, MaViTri, SoLuong) cho từng dòng phiếu; trả lỗi nếu một dòng không đủ tồn khả dụng hợp lệ.
    /// <paramref name="loaiTru"/> (nếu có) loại hẳn các cặp (MaLo, MaViTri) đó khỏi ứng viên — dùng khi gợi ý lại phần thiếu để
    /// không đề xuất lại đúng lô/ô vừa lấy thiếu (FEFO/FIFO thường chọn lại đúng lô/ô đó vì khả dụng vừa được trả lại).
    /// <paramref name="hanConToiThieu"/> (số ngày, mặc định 0): chỉ dùng lô còn hạn dùng ít nhất chừng ấy ngày, cho bên mua yêu cầu hạn
    /// còn lại (sàn thương mại điện tử thường đòi với mỹ phẩm, thực phẩm chức năng); lô không có hạn dùng luôn dùng được.
    /// </summary>
    Task<(List<(int MaCTX, int MaLo, int MaViTri, int SoLuong)> Phan, string? Loi)> PhanBo(
        PhieuXuat p, CancellationToken ct = default, ISet<(int MaLo, int MaViTri)>? loaiTru = null, int hanConToiThieu = 0);

    /// <summary>Chuyển phân bổ của <see cref="PhanBo"/> thành các dòng đề xuất (ChiTietGoiYDto) kèm lý do, sắp theo thứ tự đi lấy.</summary>
    Task<(List<ChiTietGoiYDto> ChiTiet, string? Loi)> TaoDeXuat(PhieuXuat p, CancellationToken ct = default, int hanConToiThieu = 0);
}

/// <summary>
/// Quy tắc chọn lô, ô của G1, thuần túy (không cần CSDL) nên kiểm thử trực tiếp.
/// Thứ tự lô: hết hạn sớm lấy trước (FEFO); cùng hạn hoặc không có hạn thì lô nhập trước lấy trước theo ngày nhập thật (FIFO, ngày
/// lô lần đầu vào kho theo sổ biến động); lô chưa có ngày nhập trong sổ (dữ liệu nạp sẵn) xếp sau, theo mã lô.
/// Trong một lô nằm ở nhiều ô: nếu có ô đủ hàng thì chọn ô vừa đủ nhỏ nhất (một điểm dừng, ô lẻ được lấy sạch để trống chỗ);
/// không ô nào đủ thì lấy ô nhiều hàng nhất trước để ít điểm dừng nhất.
/// </summary>
public static class QuyTacG1
{
    public sealed record UngVien(int MaLo, int MaViTri, int KhaDung, DateOnly? HanDung, DateTime? NgayNhap);

    public static (List<(int MaLo, int MaViTri, int SoLuong)> Phan, int Thieu) Chon(int canLay, IEnumerable<UngVien> ungVien)
    {
        var phan = new List<(int, int, int)>();
        var theoLo = ungVien.Where(u => u.KhaDung > 0).GroupBy(u => u.MaLo)
            .OrderBy(g => g.First().HanDung ?? DateOnly.MaxValue)
            .ThenBy(g => g.First().NgayNhap ?? DateTime.MaxValue)
            .ThenBy(g => g.Key);
        foreach (var lo in theoLo)
        {
            if (canLay <= 0) break;
            var o = lo.ToList();
            while (canLay > 0 && o.Count > 0)
            {
                var vuaDu = o.Where(x => x.KhaDung >= canLay).OrderBy(x => x.KhaDung).ThenBy(x => x.MaViTri).FirstOrDefault();
                var chon = vuaDu ?? o.OrderByDescending(x => x.KhaDung).ThenBy(x => x.MaViTri).First();
                var lay = Math.Min(canLay, chon.KhaDung);
                phan.Add((chon.MaLo, chon.MaViTri, lay));
                canLay -= lay;
                o.Remove(chon);
            }
        }
        return (phan, Math.Max(canLay, 0));
    }
}

public sealed class GoiYG1Service(TimeProvider gio, KhoDbContext? db = null) : IGoiYG1Service
{
    private KhoDbContext Db => db ?? throw new InvalidOperationException("Chưa cấu hình ConnectionStrings:KhoDb nên chưa tính được gợi ý G1.");

    /// <summary>
    /// Phân bổ lô/ô cho loại Khác, Hủy hàng theo <see cref="QuyTacG1"/> trên ô LƯU TRỮ đang hoạt động, không khóa kiểm kê, của kho
    /// xuất; lô đã hết hạn (hoặc còn hạn ít hơn <paramref name="hanConToiThieu"/> ngày) bị loại hẳn. Dùng chung cho cả việc tạo gợi ý
    /// G1 lẫn Duyệt tay trực tiếp.
    /// </summary>
    public async Task<(List<(int MaCTX, int MaLo, int MaViTri, int SoLuong)> Phan, string? Loi)> PhanBo(
        PhieuXuat p, CancellationToken ct = default, ISet<(int MaLo, int MaViTri)>? loaiTru = null, int hanConToiThieu = 0)
    {
        var hanSomNhat = DateOnly.FromDateTime(gio.GetUtcNow().UtcDateTime).AddDays(Math.Max(0, hanConToiThieu));
        var phan = new List<(int, int, int, int)>();
        var daDung = new Dictionary<(int MaLo, int MaViTri), int>();

        foreach (var d in p.ChiTiet)
        {
            var ton = (await (
                from t in Db.TonKho
                join l in Db.LoHang on t.MaLo equals l.MaLo
                join v in Db.ViTri on t.MaViTri equals v.MaViTri
                where v.MaKho == p.MaKho && v.LoaiViTri == LoaiViTriGiaTri.LuuTru && v.TrangThai == TrangThaiHoatDong.HoatDong
                      && !v.DangKhoa && (l.HanDung == null || l.HanDung >= hanSomNhat) && l.MaBT == d.MaBT
                select new { l.MaLo, t.MaViTri, KhaDung = t.SoLuongTon - t.SoLuongGiu, l.HanDung }
            ).ToListAsync(ct)).Where(u => loaiTru is null || !loaiTru.Contains((u.MaLo, u.MaViTri))).ToList();
            var ngayNhap = await NgayNhapAsync(ton.Select(u => u.MaLo).Distinct().ToList(), ct);

            // Hai dòng cùng mặt hàng trên một phiếu: trừ phần dòng trước đã lấy ở cùng (lô, ô).
            var ungVien = ton.Select(u => new QuyTacG1.UngVien(u.MaLo, u.MaViTri, u.KhaDung - daDung.GetValueOrDefault((u.MaLo, u.MaViTri)),
                u.HanDung, ngayNhap.TryGetValue(u.MaLo, out var n) ? n : null));
            var (chon, thieu) = QuyTacG1.Chon(d.SoLuong, ungVien);
            foreach (var (maLo, maViTri, soLuong) in chon)
            {
                phan.Add((d.MaCTX, maLo, maViTri, soLuong));
                daDung[(maLo, maViTri)] = daDung.GetValueOrDefault((maLo, maViTri)) + soLuong;
            }
            if (thieu > 0)
            {
                var dieuKien = hanConToiThieu > 0 ? $"còn hạn dùng ít nhất {hanConToiThieu} ngày" : "còn hạn dùng";
                return (phan, $"{await TenBienThe(d.MaBT, ct)}: không đủ tồn khả dụng ({dieuKien}, chưa khóa, đang hoạt động) để giữ chỗ (còn thiếu {thieu}).");
            }
        }
        return (phan, null);
    }

    /// <summary>Ngày nhập thật của lô: lần đầu lô có biến động tăng tồn trong sổ biến động (UTC). Lô nạp sẵn chưa có trong sổ thì không có.</summary>
    private async Task<Dictionary<int, DateTime>> NgayNhapAsync(List<int> maLo, CancellationToken ct)
        => maLo.Count == 0 ? new()
            : await Db.BienDongTon.AsNoTracking().Where(b => maLo.Contains(b.MaLo) && b.SoLuong > 0)
                .GroupBy(b => b.MaLo).Select(g => new { g.Key, Dau = g.Min(b => b.ThoiGianUtc) })
                .ToDictionaryAsync(x => x.Key, x => x.Dau, ct);

    /// <summary>
    /// Chuyển phân bổ của <see cref="PhanBo"/> thành các dòng đề xuất của gợi ý G1, kèm lý do có số liệu căn cứ (hạn dùng của lô,
    /// mã vạch ô) theo yêu cầu của khung gợi ý AI (QuyTacGoiY.KiemTraChiTiet). Không giữ chỗ tồn ở đây; chỉ thật sự giữ chỗ khi
    /// quản lý kho duyệt gợi ý (HandlerG1.ThucHien). Các dòng được sắp theo thứ tự đi lấy trong kho (mục BE của issue #22) —
    /// xấp xỉ bằng đường dẫn vị trí (tên các cấp cha nối tới ô) vì dự án chưa có dữ liệu tuyến đi thật trong kho.
    /// </summary>
    public async Task<(List<ChiTietGoiYDto> ChiTiet, string? Loi)> TaoDeXuat(PhieuXuat p, CancellationToken ct = default, int hanConToiThieu = 0)
    {
        var (phan, loi) = await PhanBo(p, ct, hanConToiThieu: hanConToiThieu);
        if (loi is not null) return (new(), loi);
        if (phan.Count == 0) return (new(), null);

        var maLo = phan.Select(x => x.MaLo).Distinct().ToList();
        var maViTri = phan.Select(x => x.MaViTri).Distinct().ToList();
        var lo = await Db.LoHang.Where(l => maLo.Contains(l.MaLo)).ToDictionaryAsync(l => l.MaLo, l => new { l.MaVachLo, l.HanDung }, ct);
        var viTri = await Db.ViTri.Where(v => maViTri.Contains(v.MaViTri)).ToDictionaryAsync(v => v.MaViTri, v => v, ct);
        var duongDan = await DuongDiAsync(p.MaKho, maViTri, ct);
        var bienThe = p.ChiTiet.ToDictionary(d => d.MaCTX, d => d.MaBT);
        var ngayNhap = await NgayNhapAsync(maLo, ct);
        var khaDung = (await Db.TonKho.AsNoTracking().Where(t => maLo.Contains(t.MaLo) && maViTri.Contains(t.MaViTri))
            .Select(t => new { t.MaLo, t.MaViTri, KhaDung = t.SoLuongTon - t.SoLuongGiu }).ToListAsync(ct))
            .ToDictionary(t => (t.MaLo, t.MaViTri), t => t.KhaDung);
        var layTaiO = phan.GroupBy(x => (x.MaLo, x.MaViTri)).ToDictionary(g => g.Key, g => g.Sum(x => x.SoLuong));
        var hanCon = hanConToiThieu > 0 ? $" Phiếu yêu cầu hàng còn hạn ít nhất {hanConToiThieu} ngày nên chỉ chọn lô đạt điều kiện này." : "";

        var sapXep = phan.OrderBy(x => duongDan.GetValueOrDefault(x.MaViTri, "")).ThenBy(x => x.MaLo).ToList();

        var chiTiet = sapXep.Select((x, i) =>
        {
            var l = lo[x.MaLo];
            var tenO = viTri[x.MaViTri].MaVachO ?? $"#{x.MaViTri}";
            // Lời thường cho người lấy hàng: lấy gì, ở đâu, vì sao lô này trước (không dùng thuật ngữ FEFO/FIFO).
            var nhap = ngayNhap.TryGetValue(x.MaLo, out var n) ? $"nhập kho ngày {TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(n, DateTimeKind.Utc), TimeZoneInfo.Local):dd/MM/yyyy}" : "chưa rõ ngày nhập nên xếp theo mã lô";
            var co = khaDung.GetValueOrDefault((x.MaLo, x.MaViTri));
            var sach = layTaiO[(x.MaLo, x.MaViTri)] >= co ? " Lấy xong thì ô hết lô này, gọn chỗ." : "";
            var lyDo = l.HanDung is DateOnly h
                ? $"Thứ tự lấy {i + 1}: lấy {x.SoLuong} cái ở ô {tenO}, lô {l.MaVachLo}. Vì lô này hết hạn sớm nhất ({h:dd/MM/yyyy}) " +
                  $"trong các lô còn dùng được, xuất trước để không bị quá hạn trong kho ({nhap}). Ô đang có {co} cái lấy được.{sach}{hanCon}"
                : $"Thứ tự lấy {i + 1}: lấy {x.SoLuong} cái ở ô {tenO}, lô {l.MaVachLo}. Hàng không có hạn dùng nên lô nhập trước xuất trước ({nhap}). " +
                  $"Ô đang có {co} cái lấy được.{sach}";
            return new ChiTietGoiYDto(bienThe[x.MaCTX], x.SoLuong, lyDo, x.MaLo, x.MaViTri);
        }).ToList();
        return (chiTiet, null);
    }

    /// <summary>Đường dẫn vị trí (tên các cấp cha nối tới từng ô, trong cùng kho) để sắp "thứ tự đi lấy" theo đường đi trong kho.</summary>
    private async Task<Dictionary<int, string>> DuongDiAsync(int maKho, List<int> oCanDuongDan, CancellationToken ct)
    {
        var tatCa = await Db.ViTri.AsNoTracking().Where(v => v.MaKho == maKho).ToListAsync(ct);
        var theoMa = tatCa.ToDictionary(v => v.MaViTri);
        string DuongDan(ViTri v) => v.MaViTriCha is int cha && theoMa.TryGetValue(cha, out var c) ? DuongDan(c) + "/" + v.TenViTri : v.TenViTri;
        return oCanDuongDan.Where(theoMa.ContainsKey).ToDictionary(ma => ma, ma => DuongDan(theoMa[ma]));
    }

    private async Task<string> TenBienThe(int maBT, CancellationToken ct)
        => await Db.BienThe.Where(b => b.MaBT == maBT).Join(Db.SanPham, b => b.MaSP, s => s.MaSP,
            (b, s) => s.TenSP + " (" + b.ThuocTinh + ")").FirstOrDefaultAsync(ct) ?? $"biến thể #{maBT}";
}
