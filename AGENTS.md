# AGENTS.md — HBR 2 Rebar (`BoredpileRebarBuilder`) Agent Playbook

Playbook deterministik untuk AI agent (Codex, Claude Code, Cursor, Antigravity, OpenCode, dan sejenisnya) saat user meminta **install / update / uninstall** add-in **HBR 2 Rebar** di mesin mereka.

- Repository: `https://github.com/daniakbar17/Revit-HBR2-Plugin`
- Add-in: **HBR 2 Rebar** (`BoredpileRebarBuilder`), mendukung **Autodesk Revit 2025, 2026, dan 2027** (x64)
- Tab Ribbon: **HBR 2 Rebar** — 4 panel, 8 fitur:
  - **Struktur Rebar** › **Rebar Fondasi**: Boredpile Rebar, Pilecap Rebar
  - **Struktur Rebar** › **Struktur Atas**: Column Rebar, Pierhead Rebar, Pedestal LRB
  - **View & Sheet**: Buat View Struktur (5 preset + auto-sheet)
  - **Anotasi**: Auto Tag Tulangan (dedup per Rebar Type & MRA)
  - **Schedule**: Rebar Schedule (BBS, filter/sort, export Excel/CSV/HTML)
- Instalasi bersifat *per-user*: tidak butuh admin, tidak menulis ke `Program Files`
- Ikuti langkah berurutan. Jangan melompati verifikasi.

### Matriks dukungan versi (acuan wajib)

| Revit | Target framework | Sumber API Revit | Status |
| --- | --- | --- | --- |
| **2025** | `net8.0-windows` | NuGet `Nice3point.Revit.Api.*` **2025.4.60** | *Compile-verified* — belum diuji runtime |
| **2026** | `net8.0-windows` | NuGet `Nice3point.Revit.Api.*` **2026.4.10** | *Compile-verified* — belum diuji runtime |
| **2027** | `net10.0-windows` | `RevitAPI.dll` lokal (fallback NuGet `2027.0.0`) | *Runtime-verified* |

- **.NET 10 SDK saja cukup** untuk mem-build ketiga versi. Jangan menyuruh user memasang .NET 8 SDK.
- Setiap versi dipasang ke folder berbeda: `%APPDATA%\Autodesk\Revit\Addins\2025`, `...\2026`, `...\2027`.

---

## 0. Aturan keamanan keras (baca dulu, jangan dilanggar)

1. **JANGAN PERNAH menyalin build `net10.0-windows` ke `%APPDATA%\Autodesk\Revit\Addins\2025` atau `...\2026`.**
   Revit 2025/2026 berjalan di .NET 8 dan tidak bisa memuat assembly .NET 10. Pasangan yang benar dan satu-satunya:
   - `Addins\2025` ← build `net8.0-windows` (NuGet 2025.4.60)
   - `Addins\2026` ← build `net8.0-windows` (NuGet 2026.4.10)
   - `Addins\2027` ← build `net10.0-windows`

   Larangan yang sama berlaku sebaliknya: jangan menaruh build `net8.0-windows` di `Addins\2027`. Jangan memindahkan/menyalin manual folder hasil build antar tahun. Bila ragu TFM suatu build, **jangan salin** — deploy ulang dengan script yang benar.

2. **Jangan membunuh proses `Revit.exe` tanpa izin eksplisit user.** Revit bisa memegang file `.rvt` yang belum disimpan. Bila DLL terkunci, **minta user menutup Revit** dan tunggu konfirmasi. `Stop-Process -Name Revit` dilarang kecuali user menyatakan setuju secara eksplisit ("ya, matikan Revit").

3. **Jangan hardcode path user lain.** Semua path berasal dari environment (`$env:APPDATA`, `$env:USERPROFILE`, `$env:ProgramFiles`, `$env:TEMP`) atau dari jawaban user.

4. **Jangan mengubah/menghapus file model user** (`.rvt`, `.rte`, `.rfa`, backup, journal) dan jangan menyentuh folder proyek pengguna.

5. **Jangan commit atau push** ke repository tanpa permintaan eksplisit user. Jangan membuat GitHub Release atau mengunggah aset tanpa permintaan eksplisit user.

6. **Jangan install software secara diam-diam.** `.NET 10 SDK` hanya boleh dipasang setelah user setuju (atau user sendiri yang memasang). Jangan mengubah ExecutionPolicy global — cukup `-ExecutionPolicy Bypass` per perintah.

7. **Hanya unduh installer dari Releases resmi repo** (`https://github.com/daniakbar17/Revit-HBR2-Plugin/releases`). Jangan memakai ZIP dari cermin/tautan pihak ketiga.

8. **Jangan deploy dengan menyalin DLL/manifest manual antar tahun.** Satu-satunya cara yang benar adalah `Deploy-Revit.ps1` (Jalur B) atau `Install-Revit.ps1` dari ZIP resmi (Jalur A).

9. **Hentikan dan tanya** bila: OS bukan Windows x64, tidak ada Revit 2025/2026/2027 terpasang, SDK 10 tidak ada dan user menolak instalasi (dan Jalur A tidak tersedia), atau muncul error yang tidak ada di playbook ini.

10. **Jangan restart ulang Revit berulang kali** atau mengotomatiskan UI Revit. Instalasi cukup menyalin file; user yang membuka Revit.

---

## 1. Pilih jalur instalasi (Jalur A vs Jalur B)

Tentukan lebih dulu; jangan mencampur langkah kedua jalur.

| Kondisi di mesin user | Jalur |
| --- | --- |
| Hanya ingin memakai add-in, dan tersedia ZIP resmi di halaman Releases | **A — Release ZIP** |
| `.NET 10 SDK` tidak terpasang / user tidak mau memasang SDK | **A — Release ZIP** |
| User ingin versi terbaru dari source, commit tertentu, atau akan memodifikasi kode | **B — Source** |
| Repo sudah ada di lokal dan SDK 10 tersedia | **B — Source** |
| Tidak ada ZIP resmi **dan** SDK 10 tidak ada / user menolak install | **Berhenti**, laporkan pilihan ke user |

Cek cepat:

```powershell
# 1) Apakah SDK 10 ada?
dotnet --list-sdks        # ada baris "10." -> Jalur B memungkinkan

# 2) Apakah Release ZIP tersedia?
$release = Invoke-RestMethod 'https://api.github.com/repos/daniakbar17/Revit-HBR2-Plugin/releases/latest' `
    -Headers @{ 'User-Agent' = 'hbr2-rebar-agent' }
$release.tag_name
$release.assets | Select-Object name, size, browser_download_url
```

- Ada aset `HBR2RebarBuilder-Revit2025-2027-v*.zip` → Jalur A tersedia.
- `Invoke-RestMethod` gagal (offline / belum ada release) → Jalur A tidak tersedia; pakai Jalur B bila SDK 10 ada, jika tidak berhenti.

---

## 2. Jalur A — Install dari GitHub Release ZIP (tanpa .NET SDK)

Tidak memerlukan Git, .NET SDK, maupun hak admin.

### Langkah A1 — Cek OS dan versi Revit terpasang

```powershell
[Environment]::Is64BitOperatingSystem      # harus True
$env:OS                                    # harus 'Windows_NT'

Get-ChildItem (Join-Path $env:ProgramFiles 'Autodesk') -Directory -Filter 'Revit*' -ErrorAction SilentlyContinue |
    Select-Object FullName
```

Jika bukan Windows x64 → berhenti. Jika tidak ada `Revit 2025/2026/2027` → berhenti, add-in tidak bisa dipakai. Simpan daftar tahun yang terpasang untuk verifikasi nanti.

### Langkah A2 — Pilih dan unduh aset ZIP

```powershell
$release = Invoke-RestMethod 'https://api.github.com/repos/daniakbar17/Revit-HBR2-Plugin/releases/latest' `
    -Headers @{ 'User-Agent' = 'hbr2-rebar-agent' }

$asset = $release.assets |
    Where-Object { $_.name -like 'HBR2RebarBuilder-Revit2025-2027-v*.zip' } |
    Select-Object -First 1

if ($null -eq $asset) { throw 'Release ZIP multi-versi tidak ditemukan — gunakan Jalur B.' }
$asset.name
$asset.browser_download_url
```

Jika aset tidak ada → lanjut ke **Jalur B** (bagian 3) bila SDK 10 tersedia; jika tidak, berhenti dan tanya user.

### Langkah A3 — Unduh dan ekstrak ke folder sementara

```powershell
$tmp = Join-Path $env:TEMP 'HBR2Rebar-Install'
if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }

$pkg = Join-Path $tmp 'pkg'
New-Item -ItemType Directory -Path $pkg -Force | Out-Null

$zipPath = Join-Path $tmp $asset.name
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $zipPath
(Get-Item -LiteralPath $zipPath).Length          # harus > 0

Expand-Archive -LiteralPath $zipPath -DestinationPath $pkg -Force
Get-ChildItem -LiteralPath $pkg | Select-Object Mode, Name
```

Jangan menjalankan installer dari dalam ZIP, dan jangan memisahkan file dari folder hasil ekstrak.

### Langkah A4 — Pastikan Revit target tidak mengunci file

```powershell
Get-Process -Name Revit -ErrorAction SilentlyContinue | Select-Object Id, MainWindowTitle
```

- Tidak ada proses → lanjut.
- Ada proses **dan** add-in sudah pernah terpasang (mis. `%APPDATA%\Autodesk\Revit\Addins\2025\BoredpileRebarBuilder` sudah ada) → **minta user menyimpan pekerjaan dan menutup Revit**, lalu tunggu konfirmasi. Jangan menutup paksa.
- Ada proses tapi instalasi pertama → installer akan memberi `[WARN]`; bila copy gagal, minta user menutup Revit lalu ulangi.

### Langkah A5 — Jalankan installer

```powershell
$installer = Join-Path $pkg 'Install-Revit.ps1'
if (-not (Test-Path -LiteralPath $installer)) {
    $installer = (Get-ChildItem -LiteralPath $pkg -Recurse -Filter 'Install-Revit.ps1' |
        Select-Object -First 1).FullName
}
if (-not $installer) { throw 'Install-Revit.ps1 tidak ada di paket — laporkan, jangan menebak layout.' }

Set-Location (Split-Path -Parent $installer)
powershell -ExecutionPolicy Bypass -File .\Install-Revit.ps1
```

Alternatif end-user: klik dua kali `Install.bat`. Installer non-interaktif; jangan menambahkan `Read-Host`/prompt.

Bila `Install-Revit.ps1` tidak ada sama sekali di paket, **jangan** menebak layout atau menyalin manual lintas tahun — laporkan bahwa format aset tidak sesuai dan gunakan Jalur B.

### Langkah A6 — Verifikasi (per tahun yang terpasang)

```powershell
$installedYears = @('2025', '2026', '2027')   # sesuaikan hasil Langkah A1
foreach ($year in $installedYears) {
    $root      = Join-Path $env:APPDATA ('Autodesk\Revit\Addins\' + $year)
    $manifest  = Test-Path -LiteralPath (Join-Path $root 'BoredpileRebarBuilder.addin')
    $dll       = Test-Path -LiteralPath (Join-Path $root 'BoredpileRebarBuilder\BoredpileRebarBuilder.dll')
    $presetDir = Join-Path $root 'BoredpileRebarBuilder\presets'
    $presets   = @(Get-ChildItem -LiteralPath $presetDir -Filter '*.json' -File -ErrorAction SilentlyContinue).Count
    '{0}  manifest={1}  dll={2}  presets={3}' -f $year, $manifest, $dll, $presets
}
```

Jangan menganggap sukses hanya karena installer selesai. Untuk setiap tahun yang dituju:
- `manifest` harus `True`
- `dll` harus `True`
- `presets` minimal **6** file JSON

### Langkah A7 — Laporkan

```text
✅ HBR 2 Rebar terpasang (Jalur A — GitHub Release ZIP)
- Release : <tag_name>
- Paket   : <nama ZIP>
- Revit   : <tahun yang terpasang + path instalasinya>
- Manifest: %APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder.addin
- DLL     : %APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder\BoredpileRebarBuilder.dll
- Presets : %APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder\presets (6 file JSON)

Buka / restart Revit <tahun>, lalu buka tab "HBR 2 Rebar".
Tersedia: Boredpile Rebar, Pilecap Rebar, Column Rebar, Pierhead Rebar, Pedestal LRB,
Buat View Struktur, Auto Tag Tulangan, dan Rebar Schedule.
```

Bersihkan folder sementara setelah verifikasi sukses (opsional, jangan hapus folder yang sedang dipakai Revit).

---

## 3. Jalur B — Install dari Source

### Langkah B1 — Verifikasi OS

```powershell
[Environment]::Is64BitOperatingSystem      # harus True
$env:OS                                    # harus 'Windows_NT'
```

Bukan Windows x64 → berhenti.

### Langkah B2 — Siapkan repo

```powershell
$repo = Join-Path $env:USERPROFILE 'Revit-HBR2-Plugin'

if (Test-Path -LiteralPath (Join-Path $repo 'BoredpileRebarBuilder.addin')) {
    Set-Location $repo
    git pull --ff-only          # sudah ada -> update, bukan clone ulang
} else {
    git clone https://github.com/daniakbar17/Revit-HBR2-Plugin.git $repo
    Set-Location $repo
}
```

Konfirmasi root repo benar sebelum lanjut:

```powershell
Test-Path .\BoredpileRebarBuilder.addin                                   # harus True
Test-Path .\src\BoredpileRebarBuilder\BoredpileRebarBuilder.csproj        # harus True
Test-Path .\scripts\Deploy-Revit.ps1                                      # harus True
Test-Path .\presets                                                       # harus True
```

Bila `git pull` gagal karena ada perubahan lokal, **jangan** `git reset --hard` atau `git checkout -- .` tanpa izin. Tampilkan `git status` dan tanya user.

### Langkah B3 — Pastikan .NET 10 SDK tersedia

```powershell
dotnet --list-sdks
```

- Ada baris yang diawali `10.` → lanjut. **Itu cukup untuk build 2025, 2026, dan 2027** (tidak perlu SDK 8).
- Tidak ada → tanyakan izin user, lalu:

```powershell
winget install --id Microsoft.DotNet.SDK.10 -e --accept-source-agreements --accept-package-agreements
```

Buka shell baru setelah instalasi, ulangi `dotnet --list-sdks`. Jika `winget` tidak tersedia atau user menolak → beralih ke **Jalur A**; jika Jalur A juga tidak tersedia, berhenti.

### Langkah B4 — Deteksi instalasi Revit

```powershell
Get-ChildItem (Join-Path $env:ProgramFiles 'Autodesk') -Directory -Filter 'Revit*' -ErrorAction SilentlyContinue |
    Select-Object FullName
```

- `Deploy-Revit.ps1` melakukan auto-detect sendiri; langkah ini untuk memastikan tahun mana yang akan dipasang.
- Tidak ada Revit 2025/2026/2027 → berhenti dan laporkan.
- Revit 2027 di lokasi non-default → siapkan `-RevitDir` (lihat B6).

### Langkah B5 — Pastikan Revit tidak sedang berjalan

```powershell
Get-Process -Name Revit -ErrorAction SilentlyContinue | Select-Object Id, MainWindowTitle
```

- Tidak ada proses → lanjut.
- Ada proses **dan** add-in sudah terpasang sebelumnya → DLL kemungkinan terkunci. **Minta user menyimpan pekerjaan dan menutup Revit**, lalu tunggu konfirmasi.
- Ada proses tapi instalasi pertama → build masih aman; deploy bisa gagal bila Revit memindai folder Addins. Bila ragu, minta user menutup Revit.

### Langkah B6 — Build dan deploy

```powershell
# Auto-detect: deploy ke semua versi Revit yang terpasang
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1

# Paksa satu versi
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2025
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2026
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2027

# Ketiga versi sekaligus
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear All

# Revit 2027 di path non-default
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1 -RevitYear 2027 -RevitDir "<path Revit 2027>"
```

- Script melakukan auto-detect versi Revit, mem-build TFM yang benar per tahun, menyalin assembly + manifest + seluruh `presets\*.json`, lalu memverifikasi.
- `-RevitDir` dipakai untuk build 2027 yang memerlukan `RevitAPI.dll` lokal. Bila beberapa tahun berada di path non-default, jalankan per tahun (`-RevitYear`).
- Exit code bukan `0` atau ada `throw` → tangani dengan tabel error di bagian 8.

### Langkah B7 — Verifikasi (per tahun yang dituju)

```powershell
$targetYears = @('2025', '2026', '2027')   # sesuaikan
foreach ($year in $targetYears) {
    $root      = Join-Path $env:APPDATA ('Autodesk\Revit\Addins\' + $year)
    $manifest  = Test-Path -LiteralPath (Join-Path $root 'BoredpileRebarBuilder.addin')
    $dll       = Test-Path -LiteralPath (Join-Path $root 'BoredpileRebarBuilder\BoredpileRebarBuilder.dll')
    $presetDir = Join-Path $root 'BoredpileRebarBuilder\presets'
    $presets   = @(Get-ChildItem -LiteralPath $presetDir -Filter '*.json' -File -ErrorAction SilentlyContinue).Count
    '{0}  manifest={1}  dll={2}  presets={3}' -f $year, $manifest, $dll, $presets
}

# Detail isi folder untuk tahun yang baru dipasang
Get-ChildItem -LiteralPath (Join-Path $env:APPDATA 'Autodesk\Revit\Addins\2027\BoredpileRebarBuilder') -File |
    Select-Object Name, Length
```

`manifest` dan `dll` harus `True`, dan `presets` minimal **6** untuk setiap tahun yang dituju.

### Langkah B8 — Laporkan

```text
✅ HBR 2 Rebar terpasang (Jalur B — Source)
- Repo    : <path repo>
- Commit  : <git log -1 --oneline>
- Manifest: %APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder.addin
- DLL     : %APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder\BoredpileRebarBuilder.dll
- Presets : %APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder\presets (6 file JSON)
- Revit   : <tahun + path instalasi>
- SDK     : <versi SDK 10 yang dipakai>

Buka / restart Revit <tahun>, lalu buka tab "HBR 2 Rebar".
Tersedia: Boredpile Rebar, Pilecap Rebar, Column Rebar, Pierhead Rebar, Pedestal LRB,
Buat View Struktur, Auto Tag Tulangan, dan Rebar Schedule.
```

Jika Revit sedang terbuka saat instalasi, ingatkan bahwa tab baru muncul setelah Revit **di-restart**.

---

## 4. Uninstall Playbook

Tutup Revit dulu (Langkah B5 di atas) agar file tidak terkunci.

```powershell
# Hapus dari versi tertentu
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear 2027

# Hapus dari semua versi
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear All

# Sekaligus hapus preferensi UI (pengaturan dialog & Rebar Schedule)
powershell -ExecutionPolicy Bypass -File .\scripts\Uninstall-Revit.ps1 -RevitYear All -RemoveUserSettings
```

Bila script tidak tersedia (checkout lama), hapus manual **hanya** untuk tahun yang diminta:

```powershell
$year = '2027'
$addins = Join-Path $env:APPDATA ('Autodesk\Revit\Addins\' + $year)
Remove-Item -LiteralPath (Join-Path $addins 'BoredpileRebarBuilder') -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $addins 'BoredpileRebarBuilder.addin') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $env:APPDATA 'BoredpileRebarBuilder') -Recurse -Force -ErrorAction SilentlyContinue  # preferensi UI (opsional)
```

Verifikasi bahwa manifest dan folder sudah hilang di setiap tahun yang dituju, lalu laporkan bahwa user perlu me-restart Revit dan tab **HBR 2 Rebar** tidak akan muncul lagi. Uninstall tidak boleh menyentuh file model atau folder proyek user.

---

## 5. Update Playbook

```powershell
Set-Location <path repo>
git pull --ff-only
powershell -ExecutionPolicy Bypass -File .\scripts\Deploy-Revit.ps1
```

- Jika `git pull` gagal karena ada perubahan lokal, **jangan** `git reset --hard` atau `git checkout -- .` tanpa izin. Tampilkan `git status` dan tanya user.
- Jika DLL terkunci: minta user menutup Revit, ulangi deploy.
- Update hanya ke tahun yang diinginkan: `-RevitYear 2025|2026|2027|All`.
- User yang memakai Jalur A tidak perlu update dari source: cukup unduh ZIP release terbaru dan jalankan `Install.bat` lagi (installer menimpa versi lama).

---

## 6. Packaging Release (hanya bila user meminta)

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Package-Release.ps1 -Version 1.0.0
```

- Menghasilkan **ZIP multi-versi** `HBR2RebarBuilder-Revit2025-2027-v<versi>.zip` di folder **`dist\`**.
- ZIP berisi installer end-user (`Install.bat`, `Install-Revit.ps1`) dan build untuk ketiga versi.
- Jangan mengunggah ZIP, membuat tag, atau membuat GitHub Release tanpa permintaan eksplisit user.

---

## 7. Development & Test

```powershell
# Build add-in
dotnet build .\src\BoredpileRebarBuilder\BoredpileRebarBuilder.csproj -c Release -p:Platform=x64

# Build 2027 dengan Revit di path non-default
dotnet build .\src\BoredpileRebarBuilder\BoredpileRebarBuilder.csproj -c Release -p:Platform=x64 -p:RevitApiDir="<path Revit 2027>"

# Unit test (console runner, tanpa membuka Revit)
dotnet run --project tests\BoredpileRebarBuilder.Tests\BoredpileRebarBuilder.Tests.csproj -c Release
```

- Test runner (`tests\BoredpileRebarBuilder.Tests`) adalah **console runner**, bukan `dotnet test`. Jalankan dengan `dotnet run` seperti di atas; exit code `0` berarti semua tes lulus.
- Saat ini terdapat **71 tes** yang mencakup bored pile, pilecap, column, pierhead, pedestal LRB, view layout/splice, auto tag dedup, dan schedule (filter/sort/export).
- Test berjalan tanpa membuka Revit. Project test hanya punya platform `x64`; jangan memaksa `-p:Platform=x86`.
- Build 2027 butuh `RevitAPI.dll` dari Revit 2027 (atau fallback NuGet `2027.0.0`); build 2025/2026 hanya butuh NuGet `Nice3point.Revit.Api.*`.
- Setelah perubahan kode, deploy ulang dengan `Deploy-Revit.ps1` agar Revit memuat DLL terbaru.
- Jangan pernah "memperbaiki" masalah deploy dengan menyalin DLL antar folder tahun (lihat aturan 0.1).
- Bila muncul `MSB3540` (`MSBuildProjectExtensionsPath` dimodifikasi), itu sisa `obj`/`bin` dari SDK lama: tutup Revit, hapus `src\BoredpileRebarBuilder\obj` dan `bin`, lalu build ulang.

---

## 8. Tabel error umum

| Gejala | Penyebab | Tindakan |
| --- | --- | --- |
| `The .NET SDK was not found` | `dotnet` tidak di PATH / SDK 10 belum ada | Pakai Jalur A, atau pasang SDK 10 (Langkah B3) lalu buka shell baru |
| `NETSDK1045` / build `net8.0-windows` gagal karena SDK terlalu lama | SDK < 10 | Pasang SDK 10; jangan memasang SDK 8 sebagai ganti |
| `Project file not found` / `Manifest not found` | Script dijalankan di luar root repo | `Set-Location` ke root repo (cek `BoredpileRebarBuilder.addin`) |
| `Could not update '...BoredpileRebarBuilder'` | DLL terkunci karena Revit berjalan | Minta user menutup Revit, ulangi deploy (jangan bunuh proses) |
| `RevitAPI.dll` tidak ditemukan / MSB3245 (2027) | `RevitApiDir` salah atau Revit 2027 tidak terpasang | Jalankan `-RevitYear 2027 -RevitDir "<path>"`, atau andalkan fallback NuGet `2027.0.0` |
| Restore NuGet gagal untuk `Nice3point.Revit.Api.*` | Mesin offline / feed NuGet tidak tersedia | Sambungkan internet atau pakai feed internal, lalu ulangi |
| Deploy sukses tapi tab tidak muncul di 2025/2026 | Build salah TFM terpasang (mis. `net10.0-windows`) | Uninstall tahun itu, deploy ulang dengan `-RevitYear 2025`/`2026`; jangan salin manual |
| Deploy sukses tapi tab tidak muncul (semua versi) | Revit belum di-restart / manifest lama | Restart Revit, ulangi verifikasi Langkah B7/A6 |
| Folder `presets` kosong / kurang dari 6 JSON | Preset tidak tersalin saat build/deploy | Deploy ulang; pastikan `presets\*.json` ada di repo |
| `MSB3540` — `MSBuildProjectExtensionsPath` dimodifikasi | Sisa `obj`/`bin` dari SDK lama | Tutup Revit, hapus `src\BoredpileRebarBuilder\obj` dan `bin`, build ulang |
| ZIP release tidak ditemukan / tidak ada aset multi-versi | Belum ada release atau aset belum diunggah | Pakai Jalur B bila SDK 10 ada; jika tidak, berhenti dan tanya user |
| `Install-Revit.ps1` tidak ada di paket | Format aset ZIP tidak sesuai | Jangan menebak layout; laporkan dan gunakan Jalur B |
| `git pull` menolak (local changes) | Working tree kotor | Tampilkan `git status`, tanya user |

---

## 9. Definition of done

Install dinyatakan selesai hanya bila semua benar:

- [ ] Jalur yang dipakai jelas tercatat: **A (Release ZIP)** atau **B (Source)**
- [ ] (Jalur A) Aset berasal dari Releases resmi repo, installer selesai tanpa error
- [ ] (Jalur B) Repo berada di commit terbaru (`git log -1 --oneline`) dan `dotnet --list-sdks` menampilkan `10.x`
- [ ] Untuk setiap tahun yang dituju: `%APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder.addin` ada
- [ ] Untuk setiap tahun yang dituju: `%APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder\BoredpileRebarBuilder.dll` ada
- [ ] Untuk setiap tahun yang dituju: `...\BoredpileRebarBuilder\presets\` berisi minimal 6 file `*.json`
- [ ] Tidak ada build `net10.0-windows` yang dipasang ke `Addins\2025` atau `Addins\2026` (dan sebaliknya)
- [ ] Tidak ada proses Revit yang ditutup paksa
- [ ] User sudah diberi instruksi restart Revit dan nama tab/tombol yang harus dicek

---

## 10. Referensi cepat

| Item | Nilai |
| --- | --- |
| Tab Ribbon | `HBR 2 Rebar` |
| Nama add-in di manifest | `HBR 2 Rebar Builder` |
| Manifest | `BoredpileRebarBuilder.addin` |
| Assembly | `BoredpileRebarBuilder.dll` |
| AddInId | `7A4E9C2D-8B1F-4E6A-9D3C-5F2B1A8E4C7D` |
| Vendor | `DANI` — Dani Workspace BIM Tools |
| Folder instalasi | `%APPDATA%\Autodesk\Revit\Addins\<tahun>\BoredpileRebarBuilder\` |
| Preset bawaan | Boredpile (Standard & PDA), Pilecap, Column, Pierhead, Pedestal LRB |
| Deploy | `scripts\Deploy-Revit.ps1` |
| Uninstall | `scripts\Uninstall-Revit.ps1` |
| Packaging | `scripts\Package-Release.ps1` |
| Test runner | `tests\BoredpileRebarBuilder.Tests` (console, 71 tes) |
