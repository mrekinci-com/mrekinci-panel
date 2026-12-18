# Mrekinci Panel

Kişisel bir görev ve proje paneli: Tududi (görevler, projeler, notlar, Beyin Fırtınası, Ajanda, hesaplar
arası geçiş, Türkçe arayüz, telefon uyumlu ekranlar) ve içindeki **Claude terminali** (tmux ile kalıcı
oturumlar, proje başına sohbet, `tududi` komutu, `claude-hesap` ile hesap değiştirme, alt satırda hesap ve
kullanım limiti). Claude Code ve Codex hazır gelir.

## Windows'a kurulum

1. [Releases](https://github.com/mrekinci-com/mrekinci-panel/releases/latest) sayfasından
   **`Mrekinci-Panel-Kurulum-<sürüm>.exe`** dosyasını indirin ve çift tıklayın.
2. Sihirbazı izleyin (İleri → Kur). WSL yoksa sihirbaz kurar: yönetici izni ister ve bilgisayarın bir kez
   yeniden başlaması gerekir; kurulum açılışta kendiliğinden devam eder.
3. Son adımda panel hesabınızı (e-posta + şifre) oluşturun. Claude Code ve Codex otomatik kurulur.
4. Panel tarayıcıda açılır (`http://localhost:9292`). Terminal sayfasında Claude ilk açılışta giriş ister:
   **Claude account with subscription**.

Panel arka planda çalışır ve Windows açılınca kendiliğinden başlar. Sağ alttaki simgeden: Paneli aç,
Terminali aç, Yeniden başlat, Kurulumu denetle, Linux komut satırı, Günlük kayıtları, Windows açılınca
başlat, Durdur ve çık.

- **Güncelleme:** yeni sürümün kurulum dosyasını çalıştırın; hesabınız, verileriniz, Claude girişleriniz ve
  sohbetleriniz korunur.
- **Kaldırma:** Ayarlar → Uygulamalar → Mrekinci Panel. Verilerin de silinip silinmeyeceği sorulur.
- **Gereksinimler:** Windows 10 (2004 ve sonrası) ya da Windows 11, 64 bit; BIOS'ta sanallaştırma açık;
  en az 4 GB boş disk; kurulum sırasında internet.
- Program imzasız olduğu için Windows "bilgisayarınızı korudu" uyarısı verebilir: **Ek bilgi → Yine de çalıştır**.

## Linux sunucuya kurulum

```bash
git clone https://github.com/mrekinci-com/mrekinci-panel ~/mrekinci-panel && ~/mrekinci-panel/host/install.sh
~/mrekinci-panel/host/start.sh --detach      # arka planda başlat
```

## Nerede ne var

| Yol | İçerik |
| --- | --- |
| `app/` | Uygulama (Tududi + Claude terminali) |
| `host/terminal/` | `launch.sh`, `run-claude.sh`, `tududi` komutu, `claude-hesap`, alt satır betiği |
| `host/install.sh`, `start.sh`, `stop.sh`, `backup.sh` | Linux sunucu kurulumu (Docker ile) |
| `distro/` | Windows'ta WSL'e kurulan Linux ortamı (systemd hizmetleri, kurulum/güncelleme betikleri) |
| `windows/Panel/` | `Panel.exe`: kurulum penceresi, hesap formu, sağ alttaki simge, güncelleme |
| `windows/installer/` | Kurulum sihirbazı (Inno Setup) |
| `ci/` | Otomatik testler |

Windows'ta veriler WSL içindeki `MrekinciPanel` ortamında durur (`%LOCALAPPDATA%\MrekinciPanel`):
ayarlar `~/.config/mrekinci-panel`, veritabanı ve yüklemeler `~/.local/share/mrekinci-panel`, projeler
`~/Projeler`. Saatlik veritabanı yedeği ve günlük Claude sohbet yedeği otomatik alınır.

## Güvenlik

- Panel yalnız bu bilgisayardan açılır (`127.0.0.1`). Terminal ağa açılmaz: ttyd yalnız uygulamanın
  erişebildiği bir UNIX soketinde çalışır; uygulama giriş yapmış ve izinli kullanıcıyı geçirir.
- Şifre hiçbir dosyaya ya da komut satırına yazılmaz (Linux'a standart girişten iletilir). Gizli anahtarlar
  kurulumda rastgele üretilir. Bu depoda gizli bilgi, veritabanı ya da sunucu adresi yoktur.
- İnternetten erişim isterseniz `panel.env` içindeki `PANEL_ACCESS_*` / `PANEL_PUBLIC_HOST` ayarları
  Cloudflare Access kapısını açar; yerel ağ/VPN adresleri `PANEL_PRIVATE_HOSTS`'a yazılır.
