# HBR 2 Rebar (`BoredpileRebarBuilder`)

Add-in Autodesk Revit untuk pembesian struktur jembatan secara parametrik dan deterministik: bored pile, pilecap, kolom/pier, pierhead, dan pedestal LRB. Semua tool berada dalam satu tab Ribbon **HBR 2 Rebar** dengan 4 panel dan 8 fitur, mulai dari pembuatan tulangan, view & sheet, anotasi otomatis, sampai bar bending schedule.

Mendukung **Revit 2025, 2026, dan 2027** (x64). Instalasi bersifat *per-user*: tidak butuh admin dan tidak menulis ke `Program Files`.

---

## Instalasi tercepat: serahkan ke AI Agent

Salin prompt di bawah ini ke AI agent pilihan Anda (Codex, Claude Code, Cursor, Antigravity, OpenCode, dan sejenisnya). Agent akan mengikuti playbook deterministik di [`AGENTS.md`](AGENTS.md) pada repo ini.

```text
Saya ingin memasang add-in Revit "HBR 2 Rebar" (BoredpileRebarBuilder) di komputer ini.

Repo    : https://github.com/daniakbar17/Revit-HBR2-Plugin
Playbook: baca AGENTS.md di repo tersebut, lalu ikuti langkahnya secara berurutan.

Aturan yang wajib dipatuhi:
1. Jangan menyalin build net10.0-windows ke Addins\2025 atau Addins\2026, dan sebaliknya.
2. Jangan membunuh proses Revit.exe tanpa izin eksplisit saya.
3. Pilih Jalur A (GitHub Release ZIP) bila aset resminya tersedia; jika tidak, gunakan Jalur B (build dari source).
4. Setelah instalasi, verifikasi BoredpileRebarBuilder.addin, BoredpileRebarBuilder.dll, dan folder presets untuk setiap tahun Revit yang terpasang.
5. Jangan commit, push, atau membuat GitHub Release.

Revit yang terpasang di mesin saya: [2025 / 2026 / 2027]
```

> Ganti bagian dalam kurung siku sesuai Revit yang terpasang, atau biarkan agent mendeteksinya sendiri.

<details>
<summary>English version of the prompt</summary>

```text
Install the Revit add-in "HBR 2 Rebar" (BoredpileRebarBuilder) on this machine.

Repo    : https://github.com/daniakbar17/Revit-HBR2-Plugin
Playbook: read AGENTS.md in that repo and follow it step by step.

Hard rules:
1. Never copy a net10.0-windows build into Addins\2025 or Addins\2026, and never the other way around.
2. Never kill Revit.exe without my explicit permission.
3. Prefer Path A (official GitHub Release ZIP); if unavailable, use Path B (build from source).
4. After installing, verify BoredpileRebarBuilder.addin, BoredpileRebarBuilder.dll, and the presets folder for every installed Revit year.
5. Do not commit, push, or create a GitHub Release.

Installed Revit version(s): [2025 / 2026 / 2027]
```

</details>

---

## Fitur: 4 panel, 8 fitur

Tab Ribbon: **HBR 2 Rebar**

| Panel | Fitur | Ringkasan |
| --- | --- | --- |
| **Struktur Rebar** › **Rebar Fondasi** | **Boredpile Rebar** | Kumpulan tulangan bored pile lengkap: besi utama, spiral per zona, sengkang pengaku, dan stek atas. |
| **Struktur Rebar** › **Rebar Fondasi** | **Pilecap Rebar** | Tulangan pilecap C1–C7: atas, bawah, pinggang, geser dengan cutout, dan cakar ayam. |
| **Struktur Rebar** › **Struktur Atas** | **Column Rebar** | Tulangan kolom/pier: utama 3-tier, U-hoop, dan cross-tie, termasuk sudut membulat. |
| **Struktur Rebar** › **Struktur Atas** | **Pierhead Rebar** | 18 markah H1-1..H7, sengkang haunch *varying freeform*, filter 3D, dan batch CSV 400+ pier. |
| **Struktur Rebar** › **Struktur Atas** | **Pedestal LRB** | Tulangan pedestal Lead Rubber Bearing: U-bar LRB, embedment ke pierhead, dan sengkang. |
| **View & Sheet** | **Buat View Struktur** | 5 preset (Bored Pile, Pile Cap, Kolom, Pierhead, Pedestal LRB) + auto-sheet dan title block. |
| **Anotasi** | **Auto Tag Tulangan** | Penempatan MRA/tag otomatis, dedup satu tag per Rebar Type, pengaturan diingat. |
| **Schedule** | **Rebar Schedule** | BBS dengan filter & sort kustom, kolom bisa diatur, export Excel/CSV/HTML dan schedule native. |

### Struktur Rebar › Rebar Fondasi

**Boredpile Rebar**
- Membuat kandang tulangan bored pile dari elemen terpilih atau preset JSON.
- Besi utama multi-segmen dengan *stagger* dan *contact splice shift*.
- Spiral/sengkang per zona (kepadatan berbeda atas–tengah–bawah), spiral sambungan, sengkang pengaku, dan stek atas.
- Mode **PDA Test** menambahkan dowel kepala, spiral kepala, cincin kepala, dan mesh kepala 2 arah.
- *Auto-split* bila tinggi tiang melebihi panjang stok, plus peringatan panjang stok.
- Preset bawaan: `HBR2-Dia1800-P147S` (119 set / 135 batang) dan `HBR2-Dia1800-P147S-PDA` (159 set / 178 batang).

**Pilecap Rebar**
- Membuat seluruh markah pilecap dalam satu kali jalan: C1/C2 atas, C3/C4 bawah, C5 pinggang, C6 geser, C7 cakar ayam.
- C6 *shear tie* otomatis *cutout* di sekitar footprint bored pile dan pier.
- Support chair C7 per baris dengan rotasi hook 90°/270°.
- Preset bawaan: `HBR2-Pilecap-P147S` (45 set / 1.020 batang pada pilecap 11.400 × 6.900 × 2.500 mm, 6 bored pile + 1 pier).

### Struktur Rebar › Struktur Atas

**Column Rebar**
- Tulangan utama 3-tier per sisi (P1/P2) dengan starter L ke luar dan sambungan lewatan.
- Sengkang U-hoop P3 mengikuti zona bawah/atas, mendukung kolom siku maupun *rounded-corner pier*.
- Cross-tie P4/P5 dengan kait seismik.
- Deteksi otomatis *embedment* dari pilecap di bawah dan tinggi dari pierhead di atas; *auto-split* untuk kolom tinggi.
- Preset bawaan: `HBR2-Column-P147S` (48 set / 2.628 batang).

**Pierhead Rebar**
- 18 markah `H1-1` hingga `H7`: sengkang melintang, U-stirrup, tulangan memanjang, side tie, web tie, dan cross-tie.
- Sengkang haunch *varying* memakai `Rebar.CreateFreeForm` + termination plane normal.
- Filter 3D berwarna per markah (`Rebar_<Mark>`) agar mudah diperiksa.
- Batch CSV untuk 400+ pier, lengkap dengan template dan laporan ringkasan.
- Preset bawaan: `HBR2-Pierhead-P147S` (51 set / 542 batang, 18 markah).

**Pedestal LRB**
- U-bar B1 (LRB) dan B2 yang tertanam ke pierhead, sengkang B3/B4/B5.
- Posisi tulangan mengikuti soffit box girder di atas pedestal.
- Preset bawaan: `HBR2-PedestalLRB-P147S` (5 set / 25 batang).

### View & Sheet

**Buat View Struktur**
- 5 preset: **Bored Pile**, **Pile Cap**, **Kolom**, **Pierhead**, dan **Pedestal LRB**.
- Preset dideteksi otomatis dari kategori, family, tipe, dan parameter Mark elemen; masih bisa diganti di dialog.
- Membuat tampak, potongan (termasuk potongan pada setiap zona sambungan besi), dan 3D isometrik.
- View diberi nama, skala, dan view template sesuai pengaturan.
- Viewport disusun otomatis pada sheet baru dengan title block pilihan; prefix nama view diambil dari Mark elemen.

### Anotasi

**Auto Tag Tulangan**
- Memindai view aktif (denah, potongan, elevasi, atau detail) lalu menempatkan **Multi-Rebar Annotation** atau tag kategori.
- Penempatan pada *paper-space rail* yang bersih di luar elemen beton, dengan offset yang bisa diatur.
- **Dedup per Rebar Type**: satu tag per tipe tulangan, sehingga tidak ada tag berulang untuk tulangan yang sama.
- Strategi, tipe tag, dan jarak terakhir diingat untuk pekerjaan berikutnya.

### Schedule

**Rebar Schedule**
- Menghitung *bar bending schedule* (BBS) dari tulangan Structural Rebar sesuai cakupan yang dipilih.
- 16 kolom default; kolom bisa dicentang, judul header diganti, dan urutannya diatur sendiri.
- Gambar bentuk memakai Rebar Shape native (Bending Detail) langsung dari Revit.
- Jumlah batang, panjang potong, total panjang, dan total berat dihitung otomatis.
- Filter dan sort multi-level (misalnya per Partition dan diameter) sebelum diekspor.
- Output: Rebar Schedule native di Revit, atau file **Excel (.xlsx)**, **CSV (.csv)**, dan **HTML** siap cetak/PDF.
- Pengaturan kolom, cakupan, dan format export terakhir diingat.

---

## Matriks dukungan Revit

| Revit | Target framework | Sumber API Revit | Status |
| --- | --- | --- | --- |
| **2025** | `net8.0-windows` | NuGet `Nice3point.Revit.Api.*` **2025.4.60** | *Compile-verified* — belum diuji runtime |
| **2026** | `net8.0-windows` | NuGet `Nice3point.Revit.Api.*` **2026.4.10** | *Compile-verified* — belum diuji runtime |
| **2027** | `net10.0-windows` | `RevitAPI.dll` lokal (fallback NuGet `2027.0.0`) | *Runtime-verified* |

- **.NET 10 SDK saja sudah cukup** untuk mem-build ketiga versi. Tidak perlu memasang .NET 8 SDK.
- Setiap versi dipasang ke folder terpisah: `%APPDATA%\Autodesk\Revit\Addins\2025`, `...\2026`, dan `...\2027`.
- Pasangan build dan folder **tidak boleh** dicampur (lihat aturan keamanan di [`AGENTS.md`](AGENTS.md)).

---

## Instalasi

### Jalur A — GitHub Release ZIP (tanpa .NET SDK, paling cepat)

Cocok untuk pengguna yang hanya ingin memakai add-in. Tidak perlu Git, .NET SDK, maupun hak admin.

1. Buka halaman [Releases](https://github.com/daniakbar17/Revit-HBR2-Plugin/releases) dan unduh aset terbaru:

   ```text
   HBR2RebarBuilder-Revit2025-2027-v*.zip
   ```

2. Ekstrak ZIP ke folder biasa (jangan menjalankan installer dari dalam ZIP).
3. Simpan pekerjaan dan tutup Revit yang sedang terbuka.
4. Jalankan installer:

   ```powershell
   # dari folder hasil ekstrak
   powershell -ExecutionPolicy Bypass -File .\Install-Revit.ps1
   ```

   atau klik dua kali `Install.bat`.

Installer mendeteksi Revit 2025/2026/2027 yang terpasang, menyalin build yang sesuai ke `%APPDATA%\Autodesk\Revit\Addins\<tahun>`, dan memasang manifest `BoredpileRebarBuilder.addin`. Setelah selesai, buka kembali Revit.

### Jalur B — Dari source / via AI Agent

Cocok bila Anda ingin versi terbaru dari source, commit tertentu, atau akan memodifikasi kode.

Prasyarat:
- **.NET 10 SDK** (`dotnet --list-sdks` menampilkan `10.x`)
- Git
- Revit 2025, 2026, atau 2027 terpasang

```powershell
git clone https://github.com/daniakbar17/Revit-HBR2-Plugin.git
cd Revit-HBR2-Plugin

# build + deploy ke semua Revit yang terdeteksi
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1
```

Deploy hanya ke tahun tertentu:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2025
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2026
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2027
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear All
```

Revit 2027 di lokasi non-default:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2027 -RevitDir "D:\Program Files\Autodesk\Revit 2027"
```

Script melakukan auto-detect versi Revit, mem-build TFM yang benar per tahun, menyalin assembly + manifest + seluruh `presets\*.json`, lalu memverifikasi hasilnya.

### Verifikasi pasca-instalasi

Jalankan untuk setiap tahun Revit yang terpasang:

```powershell
$installedYears = @('2025', '2026', '2027')   # sesuaikan
foreach ($year in $installedYears) {
    $root      = Join-Path $env:APPDATA ('Autodesk\Revit\Addins\' + $year)
    $manifest  = Test-Path -LiteralPath (Join-Path $root 'BoredpileRebarBuilder.addin')
    $dll       = Test-Path -LiteralPath (Join-Path $root 'BoredpileRebarBuilder\BoredpileRebarBuilder.dll')
    $presetDir = Join-Path $root 'BoredpileRebarBuilder\presets'
    $presets   = @(Get-ChildItem -LiteralPath $presetDir -Filter '*.json' -File -ErrorAction SilentlyContinue).Count
    '{0}  manifest={1}  dll={2}  presets={3}' -f $year, $manifest, $dll, $presets
}
```

`manifest` dan `dll` harus `True`, dan `presets` minimal 6 file JSON. Jika salah satu gagal, jangan menyalin file manual antar folder tahun — deploy ulang dengan script yang benar.

---

## Cara pakai di Revit

1. Buka model Revit, lalu buka tab Ribbon **HBR 2 Rebar**.
2. **Boredpile Rebar**: pilih satu atau lebih bored pile, pilih preset (Standard atau PDA Test), periksa ringkasan, lalu bangun.
3. **Pilecap Rebar**: pilih pilecap, periksa dimensi dan footprint bored pile/pier yang terdeteksi, cek pratinjau C1–C7, lalu bangun.
4. **Column Rebar**: pilih Structural Columns / pier, periksa dimensi serta deteksi pilecap/pierhead, cek pratinjau penampang dan elevasi, lalu bangun.
5. **Pierhead Rebar**: pilih pierhead, periksa dimensi tapered/haunched dan pratinjau 18 markah, lalu bangun — atau gunakan **Run Batch CSV** untuk banyak pier.
6. **Pedestal LRB**: pilih pedestal, periksa soffit box girder dan posisi LRB, lalu bangun.
7. **Buat View Struktur**: pilih elemen, pilih preset (Bored Pile / Pile Cap / Kolom / Pierhead / Pedestal LRB), atur nama/skala/template dan sheet, lalu generate.
8. **Auto Tag Tulangan**: buka view yang ingin dianotasi, atur strategi dan tipe tag, lalu jalankan.
9. **Rebar Schedule**: pilih cakupan, atur kolom/filter/sort, lalu buat schedule native atau export Excel/CSV/HTML.

---

## Uninstall

Tutup Revit terlebih dahulu agar file tidak terkunci.

```powershell
# hapus dari semua versi Revit
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear All

# hapus dari tahun tertentu
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear 2027

# sekaligus hapus preferensi UI (pengaturan dialog & Rebar Schedule)
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear All -RemoveUserSettings
```

Uninstall tidak menyentuh file model (`.rvt`), file keluarga (`.rfa`), atau folder proyek pengguna.

---

## Packaging release

Hanya untuk maintainer:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1 -Version 1.0.0
```

Menghasilkan ZIP multi-versi:

```text
dist\HBR2RebarBuilder-Revit2025-2027-v1.0.0.zip
```

ZIP berisi installer end-user (`Install.bat`, `Install-Revit.ps1`) dan build untuk Revit 2025, 2026, dan 2027.

---

## Build & test

Build add-in:

```powershell
dotnet build .\src\BoredpileRebarBuilder\BoredpileRebarBuilder.csproj -c Release -p:Platform=x64
```

Build Revit 2027 dengan lokasi Revit non-default:

```powershell
dotnet build .\src\BoredpileRebarBuilder\BoredpileRebarBuilder.csproj -c Release -p:Platform=x64 -p:RevitApiDir="D:\Program Files\Autodesk\Revit 2027"
```

Unit test (console runner, tanpa membuka Revit, 71 tes):

```powershell
dotnet run --project tests\BoredpileRebarBuilder.Tests\BoredpileRebarBuilder.Tests.csproj -c Release
```

Test runner mengembalikan exit code `0` bila semua tes lulus.

---

## Struktur repo

```text
BoredpileRebarBuilder/
├─ src/BoredpileRebarBuilder/          # add-in (WPF + Revit API)
│  ├─ BridgeTools/                     # auto tag, view generator, schedule (pure logic + services)
│  ├─ Column/  Pilecap/  Pierhead/  PedestalLrb/
│  ├─ Commands/  Core/  Models/  Revit/  Ribbon/  Services/  Themes/  UI/
│  └─ App.cs                           # registrasi tab "HBR 2 Rebar"
├─ presets/                            # preset JSON (bored pile, pilecap, column, pierhead, pedestal LRB)
├─ scripts/                            # Deploy-Revit.ps1, Uninstall-Revit.ps1, Package-Release.ps1
├─ tests/BoredpileRebarBuilder.Tests/  # console test runner
├─ BoredpileRebarBuilder.addin         # manifest Revit
├─ README.md
└─ AGENTS.md                           # playbook instalasi untuk AI agent
```

---

## Troubleshooting

| Gejala | Penyebab umum | Tindakan |
| --- | --- | --- |
| Tab **HBR 2 Rebar** tidak muncul | Revit belum di-restart, atau manifest tidak terpasang | Restart Revit; ulangi verifikasi manifest/DLL |
| Tab tidak muncul hanya di Revit 2025/2026 | Build `net10.0-windows` salah dipasang | Uninstall tahun itu, deploy ulang dengan `-RevitYear 2025` / `2026` |
| `Could not update ...BoredpileRebarBuilder` saat deploy | DLL terkunci karena Revit berjalan | Tutup Revit (jangan bunuh proses), lalu deploy ulang |
| `The .NET SDK was not found` | SDK 10 belum terpasang / `dotnet` tidak di PATH | Pakai Jalur A, atau pasang .NET 10 SDK lalu buka shell baru |
| `NETSDK1045` | SDK terlalu lama | Pasang .NET 10 SDK; jangan memasang SDK 8 sebagai gantinya |
| `RevitAPI.dll` tidak ditemukan / `MSB3245` | `RevitApiDir` salah atau Revit 2027 tidak terpasang | Jalankan dengan `-p:RevitApiDir="<path Revit 2027>"` |
| Folder `presets` kosong setelah instalasi | Build tidak menyalin preset | Deploy ulang; pastikan `presets\*.json` ada di repo |
| `MSB3540` (`MSBuildProjectExtensionsPath` dimodifikasi) | Sisa `obj`/`bin` dari SDK lama | Tutup Revit, hapus `src\BoredpileRebarBuilder\obj` dan `bin`, build ulang |
| `git pull` ditolak karena local changes | Working tree kotor | Tampilkan `git status` dan minta keputusan user |

Laporkan bug atau minta fitur di [Issues](https://github.com/daniakbar17/Revit-HBR2-Plugin/issues).

---

## Keamanan dan batasan

- Instalasi hanya menulis ke `%APPDATA%\Autodesk\Revit\Addins\<tahun>`; tidak ada file yang ditulis ke `Program Files`.
- Jangan mencampur build antar tahun. Build 2025/2026 adalah `net8.0-windows`; build 2027 adalah `net10.0-windows`.
- Add-in tidak mengubah file model kecuali Anda menjalankan perintah pembuatan tulangan/view/schedule di dalam Revit.
- Selalu unduh ZIP hanya dari halaman **Releases** resmi repo ini.
