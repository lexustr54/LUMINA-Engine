<div align="center">
<img src="assets/lumina.png" width="96" alt="LUMINA logo">

# LUMINA Engine
**Windows masaüstünü yerel olarak canlandır.**

[İngilizce README](README.md) · [Sürümler](https://github.com/lexustr54/LUMINA-Engine/releases)

</div>

LUMINA, C# / WPF ile hazırlanan yerel hareketli duvar kâğıdı uygulamasıdır. Abonelik, hesap, AI API veya sürekli internet gerektirmez.

## Özellikler

- MP4, WebM, MKV, GIF ve desteklenen görsel dosyaları; yerel kütüphane, ön izleme ve ekran seçimi.
- MPV D3D11 ile GPU hızlandırmalı video oynatma.
- Altı saat teması; gün, tarih ve saatin kendi yazı tipi, rengi, boyutu ve konumu.
- Fareyi takip eden yumuşak paralaks. Tıklama ve parçacık efektleri yok.
- İsteğe bağlı video sesi, çözünürlük ve optik akış ile FPS hazırlama (FFmpeg gerektirir).
- Geçici imleç özelleştirme, geri alınabilir temiz masaüstü, yerel Workshop paketleri.
- Türkçe ve İngilizce arayüz; Windows başlangıcında isteğe bağlı çalışma.

## Kurulum

1. [Releases](https://github.com/lexustr54/LUMINA-Engine/releases) bölümündeki Windows kurulum dosyasını veya taşınabilir ZIP'i indir (derleme hazır olduğunda).
2. Eski LUMINA'yı sistem tepsisinden tamamen kapat. EXE kurulumunu çalıştır veya ZIP'i çıkarıp LUMINA.exe'yi aç.
3. MPV zaten kuruluysa yeniden kurma. Gerekiyorsa kurulumun MPV seçeneğini veya MPV_KUR.bat dosyasını çalıştır. Bu tek seferlik işlem internet gerektirir.
4. Duvar kâğıdını ekle, ekranı seç ve **Uygula**. Win+D ile masaüstünü görebilirsin.

FFmpeg ve FFprobe, küçük ön izlemeler ve video optimizasyonu için isteğe bağlıdır. PATH'e eklenebilir veya programın yanındaki tools klasörüne konabilir. EXE'nin içinde .NET çalışma zamanı bulunur; SDK gerekmez.

Ayarlar ve kullanıcı medyaları `%LOCALAPPDATA%\LuminaEngine` içinde kalır. Kurulum/kaldırma bunları silmez. Projede kişisel duvar kâğıtları dağıtılmaz.

## Kaynak koddan derleme

Windows .NET 10 SDK ile `BUILD_EXE.bat` çalıştır. Inno Setup 6/7 kuruluysa `SETUP_DERLE.bat` ile kurulum EXE'si oluşturulur. GitHub Actions Windows derlemesi de mevcuttur.

**34 otomatik çekirdek testi geçti.** Windows sürümü ve sürücüye bağlı masaüstü hatalarını Issues bölümünde bildirebilirsin. Log paylaşırken kişisel dosya yollarını kaldır.

LUMINA ücretsiz kişisel kullanım içindir. Ayrı bir genel kaynak kodu lisansı seçilmemiştir; yeniden dağıtım/ticari kullanım için depo sahibiyle iletişime geç. [Üçüncü taraf kredileri](ASSET_CREDITS.md).
