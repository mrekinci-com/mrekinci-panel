using System.Globalization;

namespace PanelApp
{
    // Turkish when Windows is in Turkish, English otherwise.
    static class T
    {
        static readonly bool Tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        static string S(string tr, string en) => Tr ? tr : en;

        public static string Lang => Tr ? "tr" : "en";

        // Setup window
        public static string SetupTitle => S("Mrekinci Panel kurulumu", "Mrekinci Panel setup");
        public static string SetupSubtitle => S("Paneliniz hazırlanıyor. İlk kurulum birkaç dakika sürebilir.",
            "Getting your panel ready. The first setup can take a few minutes.");
        public static string StepWsl => S("Windows Linux altyapısı (WSL)", "Windows Subsystem for Linux (WSL)");
        public static string StepEnvironment => S("Panel ortamı", "Panel environment");
        public static string StepServices => S("Panel hizmetleri", "Panel services");
        public static string StepClaude => "Claude Code";
        public static string StepCodex => "Codex";
        public static string StepAccount => S("Hesabınız", "Your account");
        public static string NoteImport => S("kuruluyor, 1–3 dk", "installing, 1–3 min");
        public static string NoteUpdate => S("güncelleniyor", "updating");
        public static string NoteDownload => S("internetten indiriliyor", "downloading");
        public static string NoteCodexLater => S("şimdilik atlandı", "skipped for now");
        public static string ShowDetails => S("Ayrıntıları göster", "Show details");
        public static string HideDetails => S("Ayrıntıları gizle", "Hide details");
        public static string Retry => S("Tekrar dene", "Try again");
        public static string Close => S("Kapat", "Close");
        public static string Cancel => S("İptal", "Cancel");
        public static string ConfirmCancel => S(
            "Kurulum yarıda kalacak. Daha sonra sağ alttaki panel simgesinden ya da masaüstündeki kısayoldan devam edebilirsiniz.\n\nKapatılsın mı?",
            "Setup will stop here. You can continue later from the panel icon or the desktop shortcut.\n\nClose now?");

        // WSL
        public static string WslMissing => S(
            "Bu bilgisayarda Windows'un Linux altyapısı (WSL) yok. Kurulum için yönetici izni istenecek; ardından bilgisayarın bir kez yeniden başlaması gerekir.",
            "Windows Subsystem for Linux (WSL) is not installed. Installing it needs administrator permission and one restart.");
        public static string InstallWsl => S("WSL'i kur", "Install WSL");
        public static string WslDeclined => S(
            "Yönetici izni verilmediği için WSL kurulamadı. Tekrar denemek için düğmeye basın.",
            "WSL was not installed because administrator permission was not given.");
        public static string WslInstalling => S("WSL kuruluyor (birkaç dakika)…", "Installing WSL (a few minutes)…");
        public static string RestartNeeded => S(
            "WSL kuruldu. Bilgisayarın yeniden başlaması gerekiyor; açılınca kurulum kendiliğinden devam eder. Açık belgelerinizi kaydedin.",
            "WSL is installed. Windows needs to restart; setup continues by itself afterwards. Save your open work first.");
        public static string RestartNow => S("Şimdi yeniden başlat", "Restart now");
        public static string UpdateWsl => S("WSL'i güncelle", "Update WSL");

        // Errors
        public static string ErrPackageMissing => S(
            "Kurulum dosyaları eksik. Kurulum programını yeniden çalıştırın.",
            "Setup files are missing. Run the installer again.");
        public static string ErrImport => S("Panel ortamı kurulamadı.", "The panel environment could not be installed.");
        public static string ErrUpdate => S("Panel güncellenemedi; önceki sürüm çalışmaya devam ediyor.",
            "The update failed; the previous version keeps running.");
        public static string ErrBroken => S(
            "Panel ortamı yanıt vermiyor. Tekrar deneyin; düzelmezse paneli kaldırıp yeniden kurun.",
            "The panel environment does not answer. Try again; if it persists, uninstall and reinstall.");
        public static string ErrServices => S("Panel başlatılamadı.", "The panel could not be started.");
        public static string ErrClaude => S(
            "Claude Code kurulamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.",
            "Claude Code could not be installed. Check your internet connection and try again.");
        public static string ErrCodex => S("Codex kurulamadı.", "Codex could not be installed.");
        public static string ErrVirtualization => S(
            "Bilgisayarda sanallaştırma kapalı. BIOS/UEFI ayarlarında \"Virtualization\" (Intel VT-x / AMD-V) seçeneğini açın, sonra tekrar deneyin.",
            "Virtualization is turned off. Enable it in the BIOS/UEFI settings (Intel VT-x / AMD-V), then try again.");
        public static string ErrRestartForWsl => S(
            "WSL'in çalışması için bilgisayarın yeniden başlaması gerekiyor.",
            "Windows needs a restart before WSL can run.");
        public static string ErrDiskFull => S("Diskte yeterli yer yok (en az 4 GB boş alan gerekir).",
            "Not enough disk space (at least 4 GB free is needed).");
        public static string ErrPortInUse => S(
            "Panelin kullandığı 9292 numaralı kapı başka bir program tarafından kullanılıyor (örneğin eski bir kurulum). O programı kapatıp tekrar deneyin.",
            "Port 9292, used by the panel, is taken by another program (for example an older install). Close it and try again.");
        public static string ErrWslOld => S(
            "WSL sürümü eski. \"WSL'i güncelle\" düğmesiyle güncelleyin (yönetici izni ister).",
            "WSL is too old. Update it with the \"Update WSL\" button (needs administrator permission).");
        public static string ErrNoInternet => S("İnternete bağlanılamadı. Bağlantınızı kontrol edip tekrar deneyin.",
            "No internet connection. Check your connection and try again.");
        public static string ErrUnexpected => S("Beklenmeyen bir hata oldu.", "Something went wrong.");
        public static string SeeDetails => S("Ayrıntılar aşağıda ve günlük dosyasında.", "See the details below and in the log file.");

        // Account
        public static string AccountTitle => S("Panel hesabınızı oluşturun", "Create your panel account");
        public static string AccountText => S(
            "Panele bu e-posta ve şifreyle giriş yapacaksınız. Bilgileriniz yalnız bu bilgisayarda saklanır.",
            "You will sign in to the panel with this e-mail and password. They are stored only on this computer.");
        public static string Email => S("E-posta", "E-mail");
        public static string Password => S("Şifre", "Password");
        public static string PasswordAgain => S("Şifre (tekrar)", "Repeat password");
        public static string ShowPassword => S("Şifreyi göster", "Show password");
        public static string CreateAccount => S("Hesabı oluştur", "Create account");
        public static string AccountInvalidEmail => S("Geçerli bir e-posta adresi yazın.", "Enter a valid e-mail address.");
        public static string AccountShortPassword => S("Şifre en az 8 karakter olmalı.", "The password needs at least 8 characters.");
        public static string AccountMismatch => S("İki şifre aynı değil.", "The passwords do not match.");
        public static string AccountSigninFailed => S(
            "Hesap oluşturuldu ama giriş yapılamadı. Tekrar deneyin.",
            "The account was created but signing in failed. Try again.");
        public static string AccountFailed => S("Hesap oluşturulamadı.", "The account could not be created.");
        public static string Working => S("Lütfen bekleyin…", "Please wait…");

        // Done
        public static string DoneTitle => S("Paneliniz hazır", "Your panel is ready");
        public static string DoneText => S(
            "• Panel Windows açılınca arka planda kendiliğinden çalışır.\n" +
            "• Sağ alttaki simgeden paneli açabilir, yeniden başlatabilir ya da durdurabilirsiniz.\n" +
            "• Terminal sayfasında Claude ilk açılışta giriş ister: \"Claude account with subscription\" seçin.\n" +
            "• Başka bir hesabın da terminali kullanması için: sağ alttaki simge → \"Başka hesaba terminal aç\".",
            "• The panel starts in the background when Windows starts.\n" +
            "• Use the icon at the bottom right to open, restart or stop it.\n" +
            "• On the Terminal page Claude asks you to sign in the first time: choose \"Claude account with subscription\".\n" +
            "• To give another account the terminal: the icon at the bottom right → \"Terminal for another account\".");
        public static string OpenPanel => S("Paneli aç", "Open panel");

        // Terminal for another account
        public static string TermTitle => S("Başka bir hesaba terminal aç", "Open the terminal for another account");
        public static string TermText => S(
            "Panelde oluşturduğunuz başka bir hesabın da Claude terminalini kullanabilmesi için o hesabın e-postasını ve şifresini girin. Hesabın kendi terminal oturumu ve proje klasörleri olur.",
            "Enter the e-mail and password of another panel account so it can use the Claude terminal too. It gets its own terminal session and project folders.");
        public static string TermSeparate => S("Bu hesap ayrı bir Claude girişi kullansın", "This account uses its own Claude login");
        public static string TermSeparateHint => S(
            "Örneğin ikinci bir Claude aboneliği. Seçmezseniz ilk hesabınızın Claude girişi kullanılır.",
            "For example a second Claude subscription. Otherwise the first account's Claude login is used.");
        public static string TermButton => S("Terminali aç", "Open terminal");
        public static string TermNoPassword => S("Hesabın şifresini yazın.", "Enter the account's password.");
        public static string TermSigninFailed => S(
            "Bu e-posta ve şifreyle giriş yapılamadı. Hesabın Kullanıcı Yönetimi'nde var olduğunu ve şifreyi kontrol edin.",
            "Could not sign in with this e-mail and password. Check that the account exists (Manage users) and the password.");
        public static string TermFailed => S("Terminal açılamadı.", "The terminal could not be opened.");
        public static string TermSeeLog => S("Ayrıntılar günlük kayıtlarında.", "Details are in the log files.");
        public static string TermDone => S(
            "Tamam. O hesapta sayfayı yenileyin; Terminal açılır.",
            "Done. Reload the page in that account; the Terminal opens.");
        public static string TermDoneSeparate => S(
            "Tamam. O hesapta sayfayı yenileyin; Terminal açılır. Claude ilk açılışta bu hesap için ayrıca giriş isteyecek.",
            "Done. Reload the page in that account; the Terminal opens. Claude asks this account to sign in the first time.");

        // Tray
        public static string TrayOpen => S("Paneli aç", "Open panel");
        public static string TrayTerminal => S("Terminali aç", "Open terminal");
        public static string TrayRestart => S("Yeniden başlat", "Restart");
        public static string TrayCheck => S("Kurulumu denetle", "Check setup");
        public static string TrayAddTerminal => S("Başka hesaba terminal aç…", "Terminal for another account…");
        public static string TrayShell => S("Linux komut satırı", "Linux command line");
        public static string TrayLogs => S("Günlük kayıtları", "Log files");
        public static string TrayAutostart => S("Windows açılınca başlat", "Start with Windows");
        public static string TrayQuit => S("Durdur ve çık", "Stop and quit");
        public static string StatusStarting => S("başlatılıyor", "starting");
        public static string StatusRunning => S("çalışıyor", "running");
        public static string StatusDown => S("yanıt vermiyor", "not responding");
        public static string Restarted => S("Panel yeniden başlatıldı.", "The panel was restarted.");
        public static string NotResponding => S(
            "Panel yanıt vermiyor. Simgeye sağ tıklayıp \"Kurulumu denetle\"yi seçin.",
            "The panel is not responding. Right-click the icon and choose \"Check setup\".");

        // Uninstall
        public static string UninstallAskData => S(
            "Paneldeki verileriniz (görevler, notlar, projeler, Claude girişleri ve sohbetleri) de silinsin mi?\n\n" +
            "Evet: hepsi kalıcı olarak silinir.\nHayır: veriler saklanır; paneli yeniden kurarsanız kaldığınız yerden devam eder.",
            "Also delete your panel data (tasks, notes, projects, Claude logins and conversations)?\n\n" +
            "Yes: everything is deleted permanently.\nNo: the data is kept; reinstalling continues where you left off.");
    }
}
