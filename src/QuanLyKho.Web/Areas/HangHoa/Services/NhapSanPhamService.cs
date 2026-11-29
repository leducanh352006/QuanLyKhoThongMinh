using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.HangHoa.Models;
using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Areas.HangHoa.Services;

/// <summary>
/// Nhập nhiều sản phẩm và biến thể một lần từ bảng tính (file CSV lưu từ Excel, hoặc các ô copy từ Excel rồi dán vào).
/// Mỗi dòng là một biến thể; các dòng cùng tên sản phẩm gộp vào một sản phẩm.
/// <list type="bullet">
/// <item>Kiểm tra hết mọi dòng trước, theo đúng quy tắc của màn hình thêm tay (SanPhamService, BienTheService): tên, đơn vị,
/// mã vạch không trùng, kích thước và khối lượng lớn hơn 0 (gợi ý xếp ô cần các số này để tính sức chứa).</item>
/// <item>Ghi tất cả trong MỘT giao dịch: còn một dòng lỗi thì không ghi gì, tránh nhập dở dang.</item>
/// <item>Dòng có mã vạch đã có trong hệ thống được bỏ qua (không sửa hàng cũ), nên nhập lại cùng một file không tạo trùng.</item>
/// <item>Danh mục chưa có thì tạo mới; nhà cung cấp phải có sẵn (cần số điện thoại, địa chỉ nên không tự tạo) và được nối với
/// sản phẩm để phiếu nhập lọc mặt hàng theo nhà cung cấp.</item>
/// </list>
/// </summary>
public sealed class NhapSanPhamService(KhoDbContext db, IAuditService audit)
{
    public const int SoDongToiDa = 2000;

    /// <summary>Cột của bảng nhập, đúng thứ tự file mẫu. Tiêu đề so khớp không phân biệt dấu, hoa thường, phần trong ngoặc.</summary>
    public static readonly (string Khoa, string TieuDe, bool BatBuoc, string ViDu)[] Cot =
    {
        ("tensp", "Tên sản phẩm", true, "Áo sơ mi nam"),
        ("danhmuc", "Danh mục", true, "Thời trang và phụ kiện"),
        ("donvitinh", "Đơn vị tính", true, "cái"),
        ("cohandung", "Có hạn dùng", false, "không"),
        ("thuoctinh", "Thuộc tính", true, "Size M, xanh"),
        ("mavach", "Mã vạch", true, "8931234567001"),
        ("dai", "Dài (cm)", true, "30"),
        ("rong", "Rộng (cm)", true, "25"),
        ("cao", "Cao (cm)", true, "3"),
        ("khoiluong", "Khối lượng (kg)", true, "0,25"),
        ("nhacungcap", "Nhà cung cấp", false, "Công ty TNHH Dệt may Phương Nam"),
    };

    private static readonly Dictionary<string, string> TenKhac = new()
    {
        ["tensanpham"] = "tensp", ["sanpham"] = "tensp", ["ten"] = "tensp",
        ["dvt"] = "donvitinh", ["donvi"] = "donvitinh",
        ["handung"] = "cohandung", ["bienthe"] = "thuoctinh", ["barcode"] = "mavach",
        ["chieudai"] = "dai", ["chieurong"] = "rong", ["chieucao"] = "cao", ["cannang"] = "khoiluong", ["ncc"] = "nhacungcap",
    };

    // ---- Đọc bảng ----

    /// <summary>Đọc văn bản dạng bảng. Tự nhận dấu phân cách theo dòng tiêu đề: Tab (dán từ Excel), chấm phẩy hoặc phẩy (CSV).</summary>
    public static List<string[]> DocBang(string vanBan)
    {
        var dong = new List<string[]>();
        if (string.IsNullOrWhiteSpace(vanBan)) return dong;
        vanBan = vanBan.TrimStart('﻿');
        var dauTien = vanBan.Split('\n')[0];
        var phanCach = dauTien.Contains('\t') ? '\t' : dauTien.Count(c => c == ';') >= dauTien.Count(c => c == ',') ? ';' : ',';

        var o = new StringBuilder();
        var hang = new List<string>();
        var trongNhay = false;
        for (var i = 0; i < vanBan.Length; i++)
        {
            var c = vanBan[i];
            if (trongNhay)
            {
                if (c == '"' && i + 1 < vanBan.Length && vanBan[i + 1] == '"') { o.Append('"'); i++; }
                else if (c == '"') trongNhay = false;
                else o.Append(c);
            }
            else if (c == '"' && o.Length == 0) trongNhay = true;
            else if (c == phanCach) { hang.Add(o.ToString().Trim()); o.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < vanBan.Length && vanBan[i + 1] == '\n') i++;
                hang.Add(o.ToString().Trim()); o.Clear();
                if (hang.Any(x => x.Length > 0)) dong.Add(hang.ToArray());
                hang = new List<string>();
            }
            else o.Append(c);
        }
        hang.Add(o.ToString().Trim());
        if (hang.Any(x => x.Length > 0)) dong.Add(hang.ToArray());
        return dong;
    }

    /// <summary>Bỏ dấu, phần trong ngoặc, khoảng trắng và ký tự lạ; "Khối lượng (kg)" thành "khoiluong".</summary>
    public static string ChuanTieuDe(string s)
    {
        var ngoac = s.IndexOf('(');
        if (ngoac >= 0) s = s[..ngoac];
        s = s.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in s)
            if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        var k = sb.ToString();
        return TenKhac.GetValueOrDefault(k, k);
    }

    /// <summary>Số kiểu Việt Nam hoặc kiểu Anh: "0,25", "0.25", "1.200,5", "1,200.5".</summary>
    public static bool DocSo(string s, out decimal so)
    {
        s = s.Trim().Replace(" ", "");
        var phay = s.LastIndexOf(','); var cham = s.LastIndexOf('.');
        if (phay >= 0 && cham >= 0) s = phay > cham ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
        else if (phay >= 0) s = s.Replace(',', '.');
        return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out so);
    }

    public static bool? DocCoKhong(string s) => ChuanTieuDe(s) switch
    {
        "" or "khong" or "k" or "no" or "n" or "0" or "false" => false,
        "co" or "c" or "x" or "yes" or "y" or "1" or "true" => true,
        _ => null,
    };

    // ---- Kiểm tra và ghi ----

    /// <summary>Kiểm tra bảng (không ghi gì). Dùng cho bước xem trước và lặp lại ngay trước khi ghi.</summary>
    public async Task<KetQuaNhap> KiemTra(string vanBan, CancellationToken ct = default)
    {
        var kq = new KetQuaNhap();
        var bang = DocBang(vanBan);
        if (bang.Count < 2) { kq.LoiChung.Add("Không có dữ liệu: cần dòng tiêu đề và ít nhất một dòng hàng."); return kq; }
        if (bang.Count - 1 > SoDongToiDa) { kq.LoiChung.Add($"Tối đa {SoDongToiDa} dòng mỗi lần, file có {bang.Count - 1} dòng. Hãy chia nhỏ file."); return kq; }

        var viTri = new Dictionary<string, int>();
        for (var i = 0; i < bang[0].Length; i++) viTri.TryAdd(ChuanTieuDe(bang[0][i]), i);
        var thieu = Cot.Where(c => c.BatBuoc && !viTri.ContainsKey(c.Khoa)).Select(c => c.TieuDe).ToList();
        if (thieu.Count > 0)
        {
            kq.LoiChung.Add($"Thiếu cột: {string.Join(", ", thieu)}. Dòng đầu tiên phải là tiêu đề giống file mẫu.");
            return kq;
        }
        string Lay(string[] h, string khoa) => viTri.TryGetValue(khoa, out var i) && i < h.Length ? h[i].Trim() : "";

        var danhMuc = await db.DanhMuc.AsNoTracking().ToListAsync(ct);
        var sanPham = await db.SanPham.AsNoTracking().ToListAsync(ct);
        var ncc = await db.NhaCungCap.AsNoTracking().ToListAsync(ct);
        var maVachDaCo = (await db.BienThe.AsNoTracking().Select(b => b.MaVach).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var maVachTrongFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var spTrongFile = new Dictionary<string, DongNhap>(StringComparer.OrdinalIgnoreCase);

        for (var r = 1; r < bang.Count; r++)
        {
            var h = bang[r];
            var d = new DongNhap
            {
                SoDong = r + 1,
                TenSP = Lay(h, "tensp"), TenDM = Lay(h, "danhmuc"), DonViTinh = Lay(h, "donvitinh"),
                ThuocTinh = Lay(h, "thuoctinh"), MaVach = Lay(h, "mavach"), TenNCC = Lay(h, "nhacungcap"),
            };
            kq.Dong.Add(d);
            var loi = d.Loi;

            if (d.TenSP.Length is 0 or > 100) loi.Add("Tên sản phẩm trống hoặc dài quá 100 ký tự");
            if (d.TenDM.Length is 0 or > 100) loi.Add("Danh mục trống hoặc dài quá 100 ký tự");
            if (d.DonViTinh.Length is 0 or > 20) loi.Add("Đơn vị tính trống hoặc dài quá 20 ký tự");
            if (d.ThuocTinh.Length is 0 or > 100) loi.Add("Thuộc tính trống hoặc dài quá 100 ký tự (ghi \"Mặc định\" nếu sản phẩm chỉ có một loại)");
            if (d.MaVach.Length == 0) loi.Add("Mã vạch đang để trống");
            else if (d.MaVach.Length > 50) loi.Add("Mã vạch dài quá 50 ký tự");
            else if (d.MaVach.Any(c => c < 33 || c > 126))
                loi.Add($"Mã vạch \"{d.MaVach}\" có khoảng trắng hoặc chữ có dấu; chỉ dùng chữ không dấu, số, dấu gạch");

            var coHan = DocCoKhong(Lay(h, "cohandung"));
            if (coHan is null) loi.Add("Có hạn dùng phải ghi \"có\" hoặc \"không\"");
            d.CoHanDung = coHan ?? false;

            decimal So(string khoa, string ten, decimal toiDa)
            {
                var s = Lay(h, khoa);
                if (!DocSo(s, out var v) || v <= 0 || v > toiDa) { loi.Add($"{ten} phải là số lớn hơn 0 và không quá {toiDa:N0}" + (s.Length == 0 ? " (đang để trống)" : $" (đang ghi \"{s}\")")); return 0; }
                return Math.Round(v, khoa == "khoiluong" ? 3 : 2);
            }
            d.Dai = So("dai", "Dài", 999_999); d.Rong = So("rong", "Rộng", 999_999); d.Cao = So("cao", "Cao", 999_999);
            d.KhoiLuong = So("khoiluong", "Khối lượng", 9_999_999);

            if (d.MaVach.Length > 0)
            {
                if (maVachTrongFile.TryGetValue(d.MaVach, out var trung)) loi.Add($"Mã vạch trùng với dòng {trung} trong file");
                else maVachTrongFile[d.MaVach] = d.SoDong;
            }

            if (d.TenNCC.Length > 0)
            {
                var n = ncc.FirstOrDefault(x => string.Equals(x.TenNCC, d.TenNCC, StringComparison.OrdinalIgnoreCase));
                if (n is null) loi.Add($"Không có nhà cung cấp \"{d.TenNCC}\" (thêm ở màn hình Nhà cung cấp trước, hoặc để trống)");
                else d.MaNCC = n.MaNCC;
            }

            var dm = danhMuc.FirstOrDefault(x => string.Equals(x.TenDM, d.TenDM, StringComparison.OrdinalIgnoreCase));
            d.MaDM = dm?.MaDM;
            var sp = sanPham.FirstOrDefault(x => string.Equals(x.TenSP, d.TenSP, StringComparison.OrdinalIgnoreCase));
            d.MaSP = sp?.MaSP;

            // Cùng tên sản phẩm phải cùng danh mục, đơn vị, hạn dùng (so với sản phẩm đã có, hoặc với dòng đầu tiên trong file).
            if (sp is not null)
            {
                var tenDmCu = danhMuc.FirstOrDefault(x => x.MaDM == sp.MaDM)?.TenDM;
                if (!string.Equals(tenDmCu, d.TenDM, StringComparison.OrdinalIgnoreCase) || !string.Equals(sp.DonViTinh, d.DonViTinh, StringComparison.OrdinalIgnoreCase) || sp.CoHanDung != d.CoHanDung)
                    loi.Add($"Sản phẩm \"{sp.TenSP}\" đã có với danh mục {tenDmCu}, đơn vị {sp.DonViTinh}, {(sp.CoHanDung ? "có" : "không")} hạn dùng; dòng này ghi khác");
            }
            else if (d.TenSP.Length > 0)
            {
                if (spTrongFile.TryGetValue(d.TenSP, out var dau))
                {
                    if (!string.Equals(dau.TenDM, d.TenDM, StringComparison.OrdinalIgnoreCase) || !string.Equals(dau.DonViTinh, d.DonViTinh, StringComparison.OrdinalIgnoreCase) || dau.CoHanDung != d.CoHanDung)
                        loi.Add($"Cùng sản phẩm \"{d.TenSP}\" với dòng {dau.SoDong} nhưng ghi khác danh mục, đơn vị hoặc hạn dùng");
                }
                else spTrongFile[d.TenSP] = d;
            }

            if (loi.Count == 0 && maVachDaCo.Contains(d.MaVach)) d.BoQua = true;
        }

        kq.SoSanPhamMoi = kq.Dong.Where(d => d.HopLe && !d.BoQua && d.MaSP is null).Select(d => d.TenSP.ToLowerInvariant()).Distinct().Count();
        kq.DanhMucMoi = kq.Dong.Where(d => d.HopLe && !d.BoQua && d.MaDM is null).Select(d => d.TenDM).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return kq;
    }

    /// <summary>Kiểm tra lại rồi ghi mọi dòng hợp lệ trong một giao dịch. Còn dòng lỗi thì không ghi gì.</summary>
    public async Task<KetQuaNhap> Ghi(string vanBan, int maNguoiThucHien, CancellationToken ct = default)
    {
        var kq = await KiemTra(vanBan, ct);
        if (!kq.CoTheGhi) return kq;

        // Đã có giao dịch bên ngoài (vd. bài kiểm thử) thì chạy trong giao dịch đó; không thì tự mở một giao dịch.
        await using var gd = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var dmMoi = new Dictionary<string, DanhMuc>(StringComparer.OrdinalIgnoreCase);
        var spMoi = new Dictionary<string, SanPham>(StringComparer.OrdinalIgnoreCase);
        var noi = new HashSet<(int, int)>((await db.NhaCungCapSanPham.AsNoTracking().Select(x => new { x.MaNCC, x.MaSP }).ToListAsync(ct)).Select(x => (x.MaNCC, x.MaSP)));

        foreach (var d in kq.Dong.Where(d => !d.BoQua))
        {
            if (d.MaDM is null && !dmMoi.ContainsKey(d.TenDM))
            {
                var dm = new DanhMuc { TenDM = d.TenDM };
                db.DanhMuc.Add(dm); await db.SaveChangesAsync(ct);
                dmMoi[d.TenDM] = dm;
            }
            var maDM = d.MaDM ?? dmMoi[d.TenDM].MaDM;

            if (d.MaSP is null && !spMoi.ContainsKey(d.TenSP))
            {
                var sp = new SanPham { TenSP = d.TenSP, MaDM = maDM, DonViTinh = d.DonViTinh, CoHanDung = d.CoHanDung };
                db.SanPham.Add(sp); await db.SaveChangesAsync(ct);
                spMoi[d.TenSP] = sp;
            }
            var maSP = d.MaSP ?? spMoi[d.TenSP].MaSP;

            db.BienThe.Add(new BienThe { MaSP = maSP, MaVach = d.MaVach, ThuocTinh = d.ThuocTinh, Dai = d.Dai, Rong = d.Rong, Cao = d.Cao, KhoiLuong = d.KhoiLuong });
            if (d.MaNCC is int ncc && noi.Add((ncc, maSP))) db.NhaCungCapSanPham.Add(new NhaCungCapSanPham { MaNCC = ncc, MaSP = maSP });
            kq.SoBienTheDaThem++;
        }
        await db.SaveChangesAsync(ct);
        if (gd is not null) await gd.CommitAsync(ct);

        await audit.Ghi(maNguoiThucHien, "Nhập sản phẩm từ file",
            chiTiet: $"{kq.SoSanPhamMoi} sản phẩm mới, {kq.SoBienTheDaThem} biến thể, {kq.DanhMucMoi.Count} danh mục mới, bỏ qua {kq.Dong.Count(d => d.BoQua)} mã vạch đã có", ct: ct);
        kq.DaGhi = true;
        return kq;
    }

    /// <summary>Nội dung file mẫu: dòng tiêu đề và hai dòng ví dụ, phân cách bằng dấu phẩy, mã hóa UTF-8 có BOM để Excel đọc đúng tiếng Việt.</summary>
    public static byte[] FileMau()
    {
        static string O(string s) => s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Cot.Select(c => O(c.TieuDe))));
        sb.AppendLine(string.Join(",", Cot.Select(c => O(c.ViDu))));
        sb.AppendLine(string.Join(",", new[] { "Áo sơ mi nam", "Thời trang và phụ kiện", "cái", "không", "Size L, xanh", "8931234567002", "32", "26", "3", "0,28", "Công ty TNHH Dệt may Phương Nam" }.Select(O)));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }
}

/// <summary>Một dòng của bảng nhập sau khi kiểm tra.</summary>
public sealed class DongNhap
{
    public int SoDong { get; init; }
    public string TenSP { get; init; } = "";
    public string TenDM { get; init; } = "";
    public string DonViTinh { get; init; } = "";
    public bool CoHanDung { get; set; }
    public string ThuocTinh { get; init; } = "";
    public string MaVach { get; init; } = "";
    public decimal Dai { get; set; }
    public decimal Rong { get; set; }
    public decimal Cao { get; set; }
    public decimal KhoiLuong { get; set; }
    public string TenNCC { get; init; } = "";
    public int? MaNCC { get; set; }
    public int? MaDM { get; set; }
    public int? MaSP { get; set; }
    /// <summary>Mã vạch đã có trong hệ thống: không ghi lại.</summary>
    public bool BoQua { get; set; }
    public List<string> Loi { get; } = new();
    public bool HopLe => Loi.Count == 0;
}

/// <summary>Kết quả kiểm tra (và ghi) một bảng nhập.</summary>
public sealed class KetQuaNhap
{
    public List<string> LoiChung { get; } = new();
    public List<DongNhap> Dong { get; } = new();
    public int SoSanPhamMoi { get; set; }
    public List<string> DanhMucMoi { get; set; } = new();
    public int SoBienTheDaThem { get; set; }
    public bool DaGhi { get; set; }
    public int SoDongLoi => Dong.Count(d => !d.HopLe);
    public int SoDongMoi => Dong.Count(d => d.HopLe && !d.BoQua);
    public bool CoTheGhi => LoiChung.Count == 0 && Dong.Count > 0 && SoDongLoi == 0 && SoDongMoi > 0;
}
