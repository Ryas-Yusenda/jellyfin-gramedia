# Jellyfin Gramedia Metadata Plugin

Plugin metadata buku untuk Jellyfin yang mencari buku berdasarkan judul menggunakan API Gramedia. Plugin mengambil detail produk berdasarkan slug dan dapat menyediakan gambar sampul.

> [!IMPORTANT]
> **Proyek ini tidak resmi dan tidak berafiliasi dengan Gramedia.** Plugin ini tidak dibuat, disponsori, didukung, atau disahkan oleh Gramedia. Nama dan merek dagang Gramedia adalah milik pemegang haknya. Proyek ini menggunakan endpoint API publik yang dapat berubah sewaktu-waktu.

## Fitur

- Mencari buku berdasarkan judul (maksimal 5 hasil).
- Mengambil judul, penulis, ISBN, dan tanggal terbit jika tersedia.
- Menyediakan gambar sampul dari hasil pencarian Gramedia.
- Tidak memerlukan API key.

## Kompatibilitas

- Jellyfin 12.x
- .NET 10
- Dibangun dan diverifikasi menggunakan paket API Jellyfin 12.4.0.

## Instalasi

1. Di **Dashboard > Plugins > Manage Plugins > New Repository**, tambahkan URL berikut ke daftar katalog:

   ```
   https://raw.githubusercontent.com/Ryas-Yusenda/jellyfin-gramedia/master/catalog.json
   ```

2. Setelah menambahkan katalog, cari "Gramedia Metadata" di daftar plugin dan klik **Install**.

3. Setelah instalasi selesai, restart server Jellyfin Anda.

4. Di pengaturan koleksi buku, aktifkan Gramedia pada bagian penyedia metadata.

5. Segarkan metadata untuk koleksi buku Anda, dan plugin akan mulai mengambil informasi dari Gramedia.
