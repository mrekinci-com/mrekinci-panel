# mrekinci panel

Kişisel bir görev ve proje paneli: Tududi (görevler, projeler, notlar, Beyin Fırtınası,
Ajanda, hesaplar arası geçiş, Türkçe arayüz, telefon uyumlu ekranlar) ve içindeki **Claude terminali**
(tmux ile kalıcı oturumlar, proje başına sohbet, `tududi` komutu, `claude-hesap` ile hesap değiştirme, alt satırda
hesap ve kullanım limiti).

Windows'ta **WSL2** (Windows'un içindeki Ubuntu) ile çalışır; sunucudaki Linux sistemi hiç değiştirilmeden aynen
çalışır. Tarayıcıdan `http://localhost:9292` ile açılır.

## Windows'a kurulum

1. Bu depoyu indirin: yeşil **Code → Download ZIP**. ZIP'i bir klasöre çıkarın (örneğin `C:\Panel`).
2. `windows\Kur.bat` dosyasına çift tıklayın.
   - WSL/Ubuntu yoksa kurar (yönetici izni ister). Bilgisayarı yeniden başlatın; Ubuntu açılınca bir Linux
     kullanıcı adı ve şifresi belirleyin; sonra `Kur.bat`'ı **tekrar** çalıştırın.
   - Kurulum sırasında Ubuntu (Linux) şifrenizi ve panelin ilk hesabı için e-posta + şifre sorar.
   - İlk kurulum birkaç dakika sürer (uygulama derlenir, Claude Code ve Codex kurulur).
3. Masaüstündeki **Panel** kısayolu (ya da `windows\Baslat.bat`) paneli açar ve tarayıcıyı getirir.
   **Siyah pencereyi açık tutun**; Ctrl+C ya da `windows\Durdur.bat` paneli durdurur.
4. Terminal'de Claude ilk açılışta giriş ister: **Claude account with subscription** → tarayıcıda giriş.

Güncellemek için: yeni ZIP'i aynı klasörün üzerine çıkarın ve `Kur.bat`'ı tekrar çalıştırın. Verileriniz ve
ayarlarınız korunur (Ubuntu içinde `~/.local/share/mrekinci-panel` ve `~/.config/mrekinci-panel`).

## Linux sunucuya kurulum

```bash
git clone <bu depo> ~/mrekinci-panel && ~/mrekinci-panel/host/install.sh
~/mrekinci-panel/host/start.sh --detach      # arka planda başlat
```

## Nerede ne var

| Yol | İçerik |
| --- | --- |
| `app/` | Uygulama (Tududi + Claude terminali), canlı sistemle aynı kod |
| `host/terminal/` | `launch.sh`, `run-claude.sh`, `tududi` komutu, `claude-hesap`, alt satır betiği |
| `host/install.sh`, `start.sh`, `stop.sh`, `backup.sh` | Kurulum, başlatma, durdurma, saatlik yedek |
| `windows/` | `Kur.bat`, `Baslat.bat`, `Durdur.bat` |
| `~/.config/mrekinci-panel/` (Ubuntu içinde) | Ayarlar: `panel.env`, `claude-terminal.json`, `tududi.json` (gizli, yalnız siz) |
| `~/.local/share/mrekinci-panel/` | Veritabanı, yüklenen dosyalar, terminal soketi, sohbet kimlikleri, yedekler |
| `~/Projeler/` | Her Tududi projesinin klasörü (Claude orada çalışır) |

## Güvenlik

- Panel yalnız bu bilgisayardan açılır (`127.0.0.1`). Terminal ağa hiç açılmaz: ttyd yalnız uygulamanın
  erişebildiği bir UNIX soketinde çalışır; uygulama girişli ve izinli kullanıcıyı geçirir.
- Şifreler hiçbir dosyaya yazılmaz; ilk hesap kurulumda bir kez açılır. Gizli anahtarlar kurulumda rastgele
  üretilir. Bu depoda hiçbir gizli bilgi, veritabanı ya da sunucu adresi yoktur.
- İnternetten (telefon vb.) erişim isterseniz: `panel.env` içindeki `PANEL_ACCESS_*` / `PANEL_PUBLIC_HOST`
  ayarları canlı sunucudaki Cloudflare Access kapısını açar; yerel ağ/VPN adresleri `PANEL_PRIVATE_HOSTS`'a yazılır.
