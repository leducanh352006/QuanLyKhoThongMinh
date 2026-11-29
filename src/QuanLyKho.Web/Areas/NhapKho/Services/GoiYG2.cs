using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.HeThong.Models;
using QuanLyKho.Web.Areas.NhapKho.Models;
using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Areas.NhapKho.Services;

/// <summary>
/// Quy tắc gợi ý G2 "xếp hàng nhập vào ô nào" (việc T1-3, Bảng 1.3, Bảng 1.4, Bảng 2.3 dòng 3), thuần túy, không cần CSDL nên kiểm thử trực tiếp.
/// Ràng buộc cứng kiểm bằng code: q × t(v) ≤ V(p) - Vđ(p) và q × k(v) ≤ K(p) - Kđ(p), kể cả hàng đã xếp vào cùng ô ở các dòng trước của chính gợi ý này.
/// Điểm S = 0,5 × vị trí hợp tốc độ bán + 0,3 × cạnh hàng cùng loại + 0,2 × độ lấp đầy phù hợp; ô điểm cao nhất được chọn trước.
/// Vị trí hợp tốc độ bán = r × gần + (1 − r) × (1 − gần), r là tốc độ bán của mặt hàng (nhóm A: 1, B: 0,5, C: 0): hàng bán chạy
/// được đưa về ô gần khu tiếp nhận, hàng bán chậm đưa ra ô xa để nhường chỗ gần. Hàng mới chưa có lịch sử lấy r = 1 (ưu tiên gần như cũ).
/// </summary>
public static class QuyTacG2
{
    public const double TrongSoGan = 0.5, TrongSoCungHang = 0.3, TrongSoLapDay = 0.2;

    /// <summary>Số ngày lịch sử xuất kho dùng để phân nhóm bán hàng ABC.</summary>
    public const int SoNgayLichSu = 30;

    /// <summary>
    /// Phân nhóm ABC theo số lượng xuất bán trong kỳ (chỉ mặt hàng có xuất): sắp giảm dần, cộng dồn; nhóm A là các mặt hàng chiếm
    /// tới 80 % tổng lượng xuất, nhóm B tới 95 %, còn lại nhóm C. Mặt hàng làm vượt mốc vẫn thuộc nhóm trên.
    /// </summary>
    public static Dictionary<int, char> PhanNhomABC(IReadOnlyDictionary<int, int> xuatTheoBienThe)
    {
        var ds = xuatTheoBienThe.Where(x => x.Value > 0).OrderByDescending(x => x.Value).ThenBy(x => x.Key).ToList();
        var tong = (double)ds.Sum(x => x.Value);
        var kq = new Dictionary<int, char>();
        var truoc = 0.0;
        foreach (var x in ds)
        {
            kq[x.Key] = truoc < 0.80 ? 'A' : truoc < 0.95 ? 'B' : 'C';
            truoc += x.Value / tong;
        }
        return kq;
    }

    /// <summary>Tốc độ bán r theo nhóm: A = 1, B = 0,5, C = 0; null (hàng mới, chưa có lịch sử) = 1.</summary>
    public static double TocDo(char? nhom) => nhom switch { 'B' => 0.5, 'C' => 0.0, _ => 1.0 };

    /// <summary>Vị trí hợp tốc độ bán: hàng nhanh (r = 1) cần ô gần, hàng chậm (r = 0) cần ô xa.</summary>
    public static double ViTriHop(double gan, double tocDo) => tocDo * gan + (1 - tocDo) * (1 - gan);

    /// <summary>Một ô lưu trữ dùng được: thể tích và khối lượng còn nhận thêm (đã trừ hàng đang có và hàng chờ xếp), điểm gần cửa nhận, điểm cạnh hàng cùng loại (0 đến 1) và nhãn kích thước lòng ô.</summary>
    /// <paramref name="TronHan"/>: ô đang chứa lô khác hạn dùng của cùng mặt hàng (xếp vào sẽ trộn hạn, chỉ dùng khi hết ô khác).
    public sealed record OUngVien(int MaViTri, string TenViTri, decimal TheTichCon, decimal KhoiCon, double Gan, double CungHang, string? KichThuocO = null,
        bool TronHan = false);

    /// <summary>Phần hàng xếp vào một ô và độ lấp đầy của ô sau khi xếp (0 đến 1); <paramref name="TocDo"/> là tốc độ bán r của mặt hàng.</summary>
    public sealed record PhanXep(OUngVien O, int SoLuong, double LapDay, double TocDo = 1.0)
    {
        public double ViTri => ViTriHop(O.Gan, TocDo);
        public double Diem => TrongSoGan * ViTri + TrongSoCungHang * O.CungHang + TrongSoLapDay * LapDay;
    }

    /// <summary>Số đơn vị tối đa nhận thêm được, theo cả thể tích lẫn khối lượng.</summary>
    public static int ToiDa(decimal theTichCon, decimal khoiCon, decimal theTich1, decimal khoi1) =>
        Math.Min(Gioi(theTichCon, theTich1), Gioi(khoiCon, khoi1));

    private static int Gioi(decimal conLai, decimal motDonVi)
    {
        if (motDonVi <= 0) return int.MaxValue;
        var n = Math.Floor(Math.Max(conLai, 0m) / motDonVi);
        return n >= int.MaxValue ? int.MaxValue : (int)n;
    }

    /// <summary>Độ lấp đầy phù hợp: phần thể tích hoặc khối lượng còn lại của ô mà số hàng này chiếm (chiều nào chật hơn), tối đa 1.</summary>
    public static double LapDay(int soLuong, decimal theTichCon, decimal khoiCon, decimal theTich1, decimal khoi1)
    {
        var a = theTichCon > 0 ? (double)(soLuong * theTich1 / theTichCon) : 1.0;
        var b = khoiCon > 0 ? (double)(soLuong * khoi1 / khoiCon) : 1.0;
        return Math.Min(1.0, Math.Max(a, b));
    }

    /// <summary>
    /// Chia <paramref name="soLuong"/> hàng vào các ô, ô điểm cao trước, mỗi ô nhận tối đa theo sức chứa. Trả null nếu các ô không đủ chỗ.
    /// <paramref name="daDung"/>: thể tích và khối lượng mỗi ô đã bị các dòng trước của cùng gợi ý chiếm.
    /// Hai phần của cùng một dòng không có cùng số lượng (kể cả với <paramref name="daCo"/>, các lệnh xếp còn hiệu lực của dòng đó),
    /// vì StockService.ChuyenO coi hai lần chuyển trùng số lượng là gọi lặp (xem SapXepService.LapLenh).
    /// </summary>
    public static List<PhanXep>? PhanBo(
        int soLuong, decimal theTich1, decimal khoi1, IReadOnlyList<OUngVien> ungVien,
        IReadOnlyDictionary<int, (decimal TheTich, decimal Khoi)> daDung, IReadOnlyCollection<int>? daCo = null, double tocDo = 1.0)
    {
        daCo ??= Array.Empty<int>();
        var ketQua = new List<PhanXep>();
        var daChon = new HashSet<int>();
        var conLai = soLuong;
        while (conLai > 0)
        {
            PhanXep? tot = null;
            foreach (var o in ungVien)
            {
                if (daChon.Contains(o.MaViTri)) continue;
                var (theTichCon, khoiCon) = Con(o, daDung);
                var toiDa = ToiDa(theTichCon, khoiCon, theTich1, khoi1);
                if (toiDa <= 0) continue;
                var lay = Math.Min(conLai, toiDa);
                var ung = new PhanXep(o, lay, LapDay(lay, theTichCon, khoiCon, theTich1, khoi1), tocDo);
                var hon = tot is null || Math.Round(ung.Diem, 6) > Math.Round(tot.Diem, 6)
                          || (Math.Round(ung.Diem, 6) == Math.Round(tot.Diem, 6) && o.MaViTri < tot.O.MaViTri);
                if (hon) tot = ung;
            }
            if (tot is null) return null;
            ketQua.Add(tot);
            daChon.Add(tot.O.MaViTri);
            conLai -= tot.SoLuong;
        }

        // Trùng số lượng (ví dụ 5 + 5): chuyển 1 đơn vị từ ô đầu sang ô cuối nếu ô cuối còn chỗ (4 + 6); không được thì bỏ gợi ý dòng này, thủ kho xếp tay.
        if (!KhacNhau(ketQua, daCo) && ketQua.Count >= 2)
        {
            var dau = ketQua[0];
            var cuoi = ketQua[^1];
            var (theTichCon, khoiCon) = Con(cuoi.O, daDung);
            if (dau.SoLuong > 1 && ToiDa(theTichCon, khoiCon, theTich1, khoi1) >= cuoi.SoLuong + 1)
            {
                var (theTichDau, khoiDau) = Con(dau.O, daDung);
                ketQua[0] = dau with { SoLuong = dau.SoLuong - 1, LapDay = LapDay(dau.SoLuong - 1, theTichDau, khoiDau, theTich1, khoi1) };
                ketQua[^1] = cuoi with { SoLuong = cuoi.SoLuong + 1, LapDay = LapDay(cuoi.SoLuong + 1, theTichCon, khoiCon, theTich1, khoi1) };
            }
        }
        return KhacNhau(ketQua, daCo) ? ketQua : null;
    }

    /// <summary>Như <see cref="PhanBo"/>, nhưng tránh ô trộn hạn dùng; chỉ khi các ô khác không đủ chỗ mới dùng cả ô trộn hạn.</summary>
    public static List<PhanXep>? PhanBoTranhTronHan(
        int soLuong, decimal theTich1, decimal khoi1, IReadOnlyList<OUngVien> ungVien,
        IReadOnlyDictionary<int, (decimal TheTich, decimal Khoi)> daDung, IReadOnlyCollection<int>? daCo = null, double tocDo = 1.0)
        => (ungVien.Any(o => o.TronHan) ? PhanBo(soLuong, theTich1, khoi1, ungVien.Where(o => !o.TronHan).ToList(), daDung, daCo, tocDo) : null)
           ?? PhanBo(soLuong, theTich1, khoi1, ungVien, daDung, daCo, tocDo);

    private static (decimal TheTichCon, decimal KhoiCon) Con(OUngVien o, IReadOnlyDictionary<int, (decimal TheTich, decimal Khoi)> daDung)
    {
        var (theTich, khoi) = daDung.GetValueOrDefault(o.MaViTri);
        return (o.TheTichCon - theTich, o.KhoiCon - khoi);
    }

    private static bool KhacNhau(List<PhanXep> ds, IReadOnlyCollection<int> daCo) => ds.Select(x => x.SoLuong).Concat(daCo).GroupBy(x => x).All(g => g.Count() == 1);
}

/// <summary>
/// Tạo gợi ý G2 cho một phiếu nhập Đã kiểm tra: với mỗi dòng hàng đạt chưa lập lệnh xếp, đề xuất ô (hoặc nhiều ô nếu vượt sức chứa) cùng lý do có điểm S và số liệu,
/// lưu qua <see cref="IGoiYService"/> ở trạng thái Chờ duyệt. Chỉ ô lưu trữ đang hoạt động, không khóa kiểm kê, còn chỗ theo <see cref="ICapacityService"/> mới được gợi ý.
/// </summary>
public sealed class GoiYG2Service(KhoDbContext db, ICapacityService sucChua, IGoiYService goiY, IAuditService audit, TimeProvider? gio = null)
{
    public async Task<KetQua<int>> TaoGoiY(int maPN, int maND, CancellationToken ct = default)
    {
        var p = await db.PhieuNhap.AsNoTracking().Include(x => x.ChiTiet).FirstOrDefaultAsync(x => x.MaPN == maPN, ct);
        if (p is null) return KetQua<int>.Loi("Không tìm thấy phiếu nhập.", MaLoiDichVu.KhongTimThay);
        if (p.TrangThai != PhieuNhap.DaKiemTra)
            return KetQua<int>.Loi($"Chỉ gợi ý cho phiếu Đã kiểm tra, phiếu {p.SoPhieu} đang {p.TrangThai}.", MaLoiDichVu.SaiTrangThai);
        if ((await goiY.DanhSachChoDuyet(LoaiGoiY.G2, ct)).Any(g => g.ThamChieu.MaPN == maPN))
            return KetQua<int>.Loi("Phiếu này đã có gợi ý xếp hàng đang chờ duyệt. Hãy duyệt hoặc từ chối gợi ý đó trước.", MaLoiDichVu.SaiTrangThai);

        // Dòng hàng đạt còn chưa lập lệnh xếp.
        var maCTN = p.ChiTiet.Select(d => d.MaCTN).ToList();
        var lenhCu = await db.SapXep.AsNoTracking().Where(s => maCTN.Contains(s.MaCTN) && s.TrangThai != SapXep.DaHuy).ToListAsync(ct);
        var daLap = lenhCu.GroupBy(s => s.MaCTN).ToDictionary(g => g.Key, g => g.Sum(s => s.SoLuong));
        var dong = p.ChiTiet.Where(d => d.MaLo != null && (d.SLDat ?? 0) - daLap.GetValueOrDefault(d.MaCTN) > 0).OrderBy(d => d.MaCTN).ToList();
        if (dong.Count == 0) return KetQua<int>.Loi("Phiếu không còn hàng đạt nào chưa lập lệnh xếp.", MaLoiDichVu.SaiTrangThai);

        // Ô lưu trữ dùng được và khoảng cách tới khu tiếp nhận (xấp xỉ bằng số bước đi trên cây vị trí, vì chưa có dữ liệu tuyến đi thật).
        var viTri = await db.ViTri.AsNoTracking().Where(v => v.MaKho == p.MaKho).ToListAsync(ct);
        var theoMa = viTri.ToDictionary(v => v.MaViTri);
        var oXep = viTri.Where(v => v.LaO && v.LoaiViTri == LoaiViTriGiaTri.LuuTru && v.DangHoatDong && !v.DangKhoa).OrderBy(v => v.MaViTri).ToList();
        if (oXep.Count == 0) return KetQua<int>.Loi("Kho chưa có ô lưu trữ nào dùng được để gợi ý. Hãy xếp tay.", MaLoiDichVu.DuLieuKhongHopLe);

        List<int> Duong(ViTri v)
        {
            var ds = new List<int>();
            for (ViTri? x = v; x is not null && ds.Count < 20; x = x.MaViTriCha is int cha ? theoMa.GetValueOrDefault(cha) : null) ds.Insert(0, x.MaViTri);
            return ds;
        }
        var cua = viTri.Where(v => v.LoaiViTri == LoaiViTriGiaTri.TiepNhan).OrderBy(v => v.MaViTri).FirstOrDefault();
        var duongCua = cua is null ? null : Duong(cua);
        double Gan(ViTri o)
        {
            if (duongCua is null) return 0.5;
            var duong = Duong(o);
            var chung = 0;
            while (chung < duong.Count && chung < duongCua.Count && duong[chung] == duongCua[chung]) chung++;
            return 1.0 / (1 + (duong.Count - chung) + (duongCua.Count - chung));
        }

        // Hàng đang nằm trong các ô (để tính điểm cạnh hàng cùng loại) và kích thước, khối lượng của các biến thể cần xếp.
        var maO = oXep.Select(o => o.MaViTri).ToList();
        var trongO = await (from t in db.TonKho.AsNoTracking()
                            where maO.Contains(t.MaViTri) && t.SoLuongTon > 0
                            join l in db.LoHang.AsNoTracking() on t.MaLo equals l.MaLo
                            join b in db.BienThe.AsNoTracking() on l.MaBT equals b.MaBT
                            join s in db.SanPham.AsNoTracking() on b.MaSP equals s.MaSP
                            select new { t.MaViTri, b.MaBT, b.MaSP, s.MaDM, l.MaLo, l.HanDung }).Distinct().ToListAsync(ct);

        // Tốc độ bán: tổng số xuất bán (phiếu xuất loại Khác) của từng biến thể ở kho này trong 30 ngày gần nhất, theo sổ biến động.
        var tu = (gio ?? TimeProvider.System).GetUtcNow().UtcDateTime.AddDays(-QuyTacG2.SoNgayLichSu);
        var xuat = await (from bd in db.BienDongTon.AsNoTracking()
                          where bd.LoaiBienDong == LoaiBienDongGiaTri.XuatKho && bd.LoaiCT == "XK" && bd.ThoiGianUtc >= tu
                          join v in db.ViTri.AsNoTracking() on bd.MaViTri equals v.MaViTri
                          where v.MaKho == p.MaKho
                          join px in db.PhieuXuat.AsNoTracking() on bd.MaCT equals px.MaPX
                          where px.LoaiPhieu == QuanLyKho.Web.Areas.XuatKho.Models.PhieuXuat.Khac
                          join l in db.LoHang.AsNoTracking() on bd.MaLo equals l.MaLo
                          group bd by l.MaBT into g
                          select new { MaBT = g.Key, SoLuong = -g.Sum(x => x.SoLuong) }).ToDictionaryAsync(x => x.MaBT, x => x.SoLuong, ct);
        var nhom = QuyTacG2.PhanNhomABC(xuat);
        var lo = await db.LoHang.AsNoTracking().Where(l => dong.Select(d => d.MaLo).Contains(l.MaLo)).ToDictionaryAsync(l => l.MaLo, l => l.HanDung, ct);
        var maBT = dong.Select(d => d.MaBT).Distinct().ToList();
        var bienThe = await (from b in db.BienThe.AsNoTracking()
                             where maBT.Contains(b.MaBT)
                             join s in db.SanPham.AsNoTracking() on b.MaSP equals s.MaSP
                             select new { b.MaBT, b.MaSP, s.MaDM, s.TenSP, b.ThuocTinh, b.Dai, b.Rong, b.Cao, b.KhoiLuong }).ToDictionaryAsync(x => x.MaBT, ct);

        var daDung = new Dictionary<int, (decimal TheTich, decimal Khoi)>();
        var sucChuaCache = new Dictionary<(int MaViTri, int MaBT), KetQuaSucChua>();
        var chiTiet = new List<ChiTietGoiYDto>();
        var khongXep = new List<string>();
        foreach (var d in dong)
        {
            var bt = bienThe[d.MaBT];
            var theTich1 = bt.Dai * bt.Rong * bt.Cao;
            var canXep = d.SLDat!.Value - daLap.GetValueOrDefault(d.MaCTN);
            var ten = (bt.TenSP + " " + bt.ThuocTinh).Trim();

            var ktHang = $"{Canh(bt.Dai)}×{Canh(bt.Rong)}×{Canh(bt.Cao)} cm";
            var hanMoi = d.MaLo is int ml ? lo.GetValueOrDefault(ml) : null;
            // Nhóm bán: có xuất trong 30 ngày thì theo ABC; không xuất nhưng đang có tồn ở ô lưu trữ là hàng chậm (C); chưa từng có là hàng mới.
            char? nhomBan = nhom.TryGetValue(d.MaBT, out var nb) ? nb : trongO.Any(x => x.MaBT == d.MaBT) ? 'C' : null;
            var tocDo = QuyTacG2.TocDo(nhomBan);
            // Viết bằng lời thường cho thủ kho đọc: không dùng ký hiệu nhóm A/B/C hay tên thuật toán.
            var soXuat = $"{QuyTacG2.SoNgayLichSu} ngày qua xuất {xuat.GetValueOrDefault(d.MaBT)}";
            var moTaNhom = nhomBan switch
            {
                null => "hàng mới, chưa bán lần nào nên ưu tiên ô gần lối đi",
                'A' => $"hàng bán chạy ({soXuat}) nên ưu tiên ô gần lối đi để lấy nhanh",
                'C' => $"hàng bán chậm ({soXuat}) nên để ô xa, nhường ô gần cho hàng bán chạy",
                _ => $"hàng bán vừa ({soXuat}) nên ô gần hay xa đều được",
            };
            var ungVien = new List<QuyTacG2.OUngVien>();
            foreach (var o in oXep)
            {
                // Hỏi ICapacityService (đã kiểm tra lọt lòng 3D, hàng đang có và hàng chờ xếp) để lấy thể tích, khối lượng còn lại của ô; lưu đệm theo cặp (Ô, Biến thể).
                if (!sucChuaCache.TryGetValue((o.MaViTri, d.MaBT), out var sc))
                {
                    sc = await sucChua.KiemTra(o.MaViTri, d.MaBT, 1, ct);
                    sucChuaCache[(o.MaViTri, d.MaBT)] = sc;
                }
                if ((sc.SoLuongToiDaThem ?? 0) <= 0) continue;
                var cungHang = trongO.Where(x => x.MaViTri == o.MaViTri)
                    .Select(x => x.MaBT == d.MaBT ? 1.0 : x.MaSP == bt.MaSP ? 0.7 : x.MaDM == bt.MaDM ? 0.4 : 0.0)
                    .DefaultIfEmpty(0.0).Max();
                var ktO = o.Dai is not null ? $"{Canh(o.Dai.Value)}×{Canh(o.Rong ?? 0)}×{Canh(o.Cao ?? 0)} cm" : null;
                var tronHan = trongO.Any(x => x.MaViTri == o.MaViTri && x.MaBT == d.MaBT && x.MaLo != d.MaLo && x.HanDung != hanMoi);
                ungVien.Add(new QuyTacG2.OUngVien(o.MaViTri, o.TenViTri, sc.TheTichConLaiCm3, sc.KhoiLuongConLaiKg, Gan(o), cungHang, ktO, tronHan));
            }

            var phan = QuyTacG2.PhanBoTranhTronHan(canXep, theTich1, bt.KhoiLuong, ungVien, daDung,
                lenhCu.Where(s => s.MaCTN == d.MaCTN).Select(s => s.SoLuong).ToList(), tocDo);
            if (phan is null) { khongXep.Add($"{ten} (cần xếp {canXep}): không ô lưu trữ nào vừa kích thước hàng hoặc còn đủ chỗ"); continue; }
            foreach (var x in phan)
            {
                var (theTichDung, khoiDung) = daDung.GetValueOrDefault(x.O.MaViTri);
                var soTranh = x.O.TronHan ? 0 : ungVien.Count(o => o.TronHan);
                var lyDo = TaoLyDoGoiY(x, ten, ktHang, x.O.TheTichCon - theTichDung, x.O.KhoiCon - khoiDung, moTaNhom, soTranh);
                daDung[x.O.MaViTri] = (theTichDung + x.SoLuong * theTich1, khoiDung + x.SoLuong * bt.KhoiLuong);
                chiTiet.Add(new ChiTietGoiYDto(d.MaBT, x.SoLuong, lyDo, d.MaLo, x.O.MaViTri));
            }
        }

        if (chiTiet.Count == 0) return KetQua<int>.Loi("Không có gợi ý nào: " + string.Join("; ", khongXep) + ". Hãy xếp tay.", MaLoiDichVu.VuotSucChua);
        var kq = await goiY.Tao(LoaiGoiY.G2, new ThamChieuGoiY(MaPN: maPN), chiTiet, ct);
        if (!kq.ThanhCong) return kq;

        await audit.Ghi(maND, "Tạo gợi ý G2", LoaiChungTu.NK, maPN, $"{p.SoPhieu}: {chiTiet.Count} dòng đề xuất", ct);
        var luu = khongXep.Count == 0 ? "" : " Chưa gợi ý được: " + string.Join("; ", khongXep) + " (xếp tay các dòng này).";
        return KetQua<int>.Ok(kq.GiaTri, $"Đã tạo gợi ý xếp hàng cho phiếu {p.SoPhieu}: {chiTiet.Count} dòng đề xuất, chờ duyệt.{luu}");
    }

    private static string Hoa(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    private static string So(double v) => v.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

    private static string Canh(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

    public static string TaoLyDoGoiY(
        QuyTacG2.PhanXep x,
        string ten,
        string? kichThuocBT = null,
        decimal? theTichConThuc = null,
        decimal? khoiConThuc = null,
        string? moTaNhom = null,
        int soOTranhTronHan = 0)
    {
        var theTich = theTichConThuc ?? x.O.TheTichCon;
        var khoi = khoiConThuc ?? x.O.KhoiCon;
        // Lý do viết cho người dùng bình thường đọc hiểu: nói thẳng "xếp gì vào đâu, vì sao", số liệu kèm đơn vị,
        // điểm chấm quy về thang 100. Cách tính điểm (trọng số 0,5 / 0,3 / 0,2) giữ nguyên, chỉ đổi cách diễn đạt.
        var viTri = x.O.Gan >= 0.67 ? "ô này ở gần lối đi" : x.O.Gan <= 0.33 ? "ô này ở xa lối đi" : "ô này ở khoảng giữa";
        var vi = moTaNhom is null ? $" {Hoa(viTri)}." : $" {Hoa(moTaNhom)}; {viTri}.";
        var cung = x.O.CungHang >= 1.0 ? " Ô đã có sẵn đúng mặt hàng này, để chung cho dễ tìm."
            : x.O.CungHang >= 0.7 ? " Ô đang có cùng sản phẩm (khác màu hoặc cỡ), để gần nhau cho dễ tìm."
            : x.O.CungHang >= 0.4 ? " Ô đang có hàng cùng nhóm hàng."
            : "";
        var lap = (int)Math.Round(x.LapDay * 100);
        var day = lap >= 50 ? $" Số hàng này dùng khoảng {lap}% chỗ trống còn lại của ô, đỡ phí chỗ." : "";
        var moTaKt = kichThuocBT is not null && x.O.KichThuocO is not null
            ? $" Hàng {kichThuocBT} lọt vừa ô {x.O.KichThuocO}."
            : "";
        var tron = x.O.TronHan ? " Lưu ý: ô đang có lô khác hạn dùng của cùng mặt hàng; các ô khác không đủ chỗ nên phải xếp chung, khi lấy nhớ quét đúng lô."
            : soOTranhTronHan > 0 ? $" Đã bỏ qua {soOTranhTronHan} ô đang chứa lô khác hạn dùng để không lẫn hạn." : "";
        var lyDo = $"Xếp {x.SoLuong} {ten} vào {x.O.TenViTri}." + vi + cung + day + tron + moTaKt +
                   $" Trước khi xếp ô còn {Math.Round(theTich)} cm³ và {Math.Round(khoi, 2)} kg." +
                   $" Mức phù hợp {Math.Round(x.Diem * 100)}/100 (càng cao càng nên chọn).";
        // Khung gợi ý giới hạn lý do 500 ký tự (cột ChiTietGoiY.LyDo); tên hàng, tên ô quá dài thì cắt bớt phần cuối.
        return lyDo.Length <= 500 ? lyDo : lyDo[..497] + "...";
    }
}

/// <summary>
/// Bộ xử lý gợi ý G2 cho khung gợi ý AI dùng chung (T4-8): khi thủ kho duyệt (hoặc sửa rồi duyệt), lập lệnh sắp xếp tới đúng các ô đã chọn bằng
/// <see cref="SapXepService.LapLenh"/>, nên mọi ràng buộc (phiếu Đã kiểm tra, ô lưu trữ cùng kho, ô không khóa, sức chứa) được kiểm lại, kể cả khi gợi ý đã cũ
/// hoặc người duyệt chọn ô khác (lỗi nêu rõ thiếu thể tích hay khối lượng). Không chạm hàng thật: thủ kho vẫn quét mã ô và mã lô để xác nhận từng lệnh.
/// Một dòng lỗi thì khung hoàn tác cả lần duyệt, gợi ý vẫn Chờ duyệt và thủ kho lập lệnh tay được.
/// </summary>
public sealed class HandlerG2(IStockService ton, ICapacityService sucChua, IAuditService audit, KhoDbContext? db = null) : IGoiYHandler
{
    public LoaiGoiY Loai => LoaiGoiY.G2;

    public async Task<KetQua<ThamChieuGoiY>> ThucHien(GoiYDto goiY, int maNguoiDuyet, CancellationToken ct = default)
    {
        if (db is null)
            return KetQua<ThamChieuGoiY>.Loi("Chưa cấu hình ConnectionStrings:KhoDb nên chưa duyệt được gợi ý G2.", MaLoiDichVu.ChuaCoXuLy);
        if (goiY.ThamChieu.MaPN is not int maPN)
            return KetQua<ThamChieuGoiY>.Loi("Gợi ý G2 phải gắn phiếu nhập.", MaLoiDichVu.DuLieuKhongHopLe);

        var p = await db.PhieuNhap.AsNoTracking().Include(x => x.ChiTiet).FirstOrDefaultAsync(x => x.MaPN == maPN, ct);
        if (p is null) return KetQua<ThamChieuGoiY>.Loi("Không còn thấy phiếu nhập của gợi ý.", MaLoiDichVu.KhongTimThay);

        var maCTN = p.ChiTiet.Select(d => d.MaCTN).ToList();
        var daLap = (await db.SapXep.AsNoTracking().Where(s => maCTN.Contains(s.MaCTN) && s.TrangThai != SapXep.DaHuy).ToListAsync(ct))
            .GroupBy(s => s.MaCTN).ToDictionary(g => g.Key, g => g.Sum(s => s.SoLuong));
        var conLai = p.ChiTiet.ToDictionary(d => d.MaCTN, d => (d.SLDat ?? 0) - daLap.GetValueOrDefault(d.MaCTN));   // hàng đạt còn chưa lập lệnh của từng dòng

        var sx = new SapXepService(db, ton, sucChua, audit);
        foreach (var c in goiY.ChiTiet)
        {
            if (c.MaViTri is not int maO)
                return KetQua<ThamChieuGoiY>.Loi($"Mỗi dòng gợi ý G2 phải có ô (biến thể #{c.MaBT}).", MaLoiDichVu.DuLieuKhongHopLe);
            // Dòng "Sửa rồi duyệt" do người duyệt chỉnh nên không tin MaLo: bắt buộc có lô và khớp cả biến thể lẫn lô của một dòng hàng đạt còn chờ xếp.
            if (c.MaLo is not int maLo)
                return KetQua<ThamChieuGoiY>.Loi($"Mỗi dòng gợi ý G2 phải có lô (biến thể #{c.MaBT}).", MaLoiDichVu.DuLieuKhongHopLe);
            var d = p.ChiTiet.OrderBy(x => x.MaCTN)
                .FirstOrDefault(x => x.MaBT == c.MaBT && x.MaLo == maLo && conLai[x.MaCTN] >= c.SoLuong);
            if (d is null)
                return KetQua<ThamChieuGoiY>.Loi($"Biến thể #{c.MaBT}, lô #{maLo}, số lượng {c.SoLuong} không khớp dòng hàng đạt còn chờ xếp nào của phiếu; phiếu có thể đã đổi sau khi tạo gợi ý hoặc lô bị sửa sai.", MaLoiDichVu.DuLieuKhongHopLe);

            var kq = await sx.LapLenh(d.MaCTN, maO, c.SoLuong, false, maNguoiDuyet, ct);   // không tự chia: đúng ô đã duyệt hoặc báo lỗi
            if (!kq.ThanhCong) return KetQua<ThamChieuGoiY>.Loi(kq.ThongBao ?? "Không lập được lệnh sắp xếp.", kq.MaLoi);
            conLai[d.MaCTN] -= c.SoLuong;
        }
        return KetQua<ThamChieuGoiY>.Ok(new ThamChieuGoiY(MaPN: maPN));
    }
}
