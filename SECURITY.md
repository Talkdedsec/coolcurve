# Security

## Reporting

Please do not open a public issue for a vulnerability. Use **Security → Report a vulnerability** on this repository.

## What to know

- CoolCurve runs with admin rights, because Windows allows fan control only that way. Keep `coolcurve.exe` in a folder that other accounts cannot write to, such as one under `Program Files`, above all if you turn on **Start with Windows**.
- It makes no network connections. The links in Settings open in your browser.
- On Uniwill boards it can write only to the short list of controller addresses in `Ec.CanWrite`.
- A laptop profile decides which controller registers are written. Treat a profile from someone else like a program from someone else.
- Profiles use the PawnIO driver, which you install yourself and which checks the signature of its module.

---

# Güvenlik

Açığı herkese açık bir issue olarak yazma; bu deponun **Security → Report a vulnerability** bölümünü kullan.

- CoolCurve yönetici yetkisiyle çalışır, çünkü Windows fan kontrolüne yalnız böyle izin verir. `coolcurve.exe` dosyasını başka hesapların yazamayacağı bir klasörde tut (örneğin `Program Files` altında), özellikle **Windows ile başlat** açıksa.
- İnternete bağlanmaz. Ayarlar'daki bağlantılar tarayıcında açılır.
- Uniwill kasalarda yalnız `Ec.CanWrite` içindeki adreslere yazabilir.
- Laptop profili hangi adreslere yazılacağını belirler. Başkasından gelen profile, başkasından gelen program gibi davran.
- Profiller PawnIO sürücüsünü kullanır; onu sen kurarsın, modülünün imzasını sürücü denetler.
