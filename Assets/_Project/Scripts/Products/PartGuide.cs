// ============================================================================
// Almost Original: Fake & Flip Simulator · PartGuide.cs
// Mekanik: Parça açıklamaları: parçanın ne işe yaradığı ve bozulunca ne olduğu.
// Neden:   Tamir mini oyununda oyuncunun neden o parçayı değiştirdiğini anlaması için.
// ============================================================================

using System.Collections.Generic;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Parça açıklamaları: oyuncuya parçanın ne işe yaradığını ve bozulunca ne olduğunu anlatır.
    /// Tamir ve söküm mini oyunlarında parça adına tıklayınca ya da parça sökülürken gösterilir.
    /// Anahtar parça adıdır (ürün dosyasındaki Parts listesindeki ad). Yeni parça eklersen buraya da yaz;
    /// yazmazsan genel bir açıklama çıkar. Sözlük bir kez kurulur, arama O(1).
    /// </summary>
    public static class PartGuide
    {
        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            // Elektronik
            { "Kasa", "Ürünün dış gövdesi; içini korur. Sökmeden içeriye ulaşamazsın. Çizik ya da çatlak değeri düşürür." },
            { "Ekran", "Görüntünün çıktığı panel. Bozuksa ya hiç görüntü yoktur ya da çatlak ve ölü pikseller vardır." },
            { "Batarya", "Cihazın enerji deposu. Bozuksa çabuk biter, şarj almaz ya da şişer. Şişmiş batarya tehlikelidir." },
            { "Pil", "Küçük enerji deposu. Bozuksa cihaz açılmaz ya da çok çabuk kapanır." },
            { "Anakart", "Cihazın beyni; bütün parçalar buna bağlıdır. Bozuksa cihaz hiç açılmaz. En içte durur, en pahalı parçadır." },
            { "Kamera", "Fotoğraf ve video çeken modül. Bozuksa görüntü bulanık ya da siyah çıkar." },
            { "Klavye", "Tuş takımı. Üstüne sıvı döküldüyse tuşlar yapışır ya da hiç basmaz." },
            { "Şarj aleti", "Prizden cihaza akım veren adaptör. Bozuksa cihaz şarj olmaz; önce bundan şüphelen, en ucuz çözüm." },
            { "Şarj kutusu", "Kulaklıkları hem saklayan hem şarj eden kutu. Bozuksa kulaklıklar dolmaz." },
            { "Sol kulaklık", "Sol tekli kulaklık; içinde hoparlör ve küçük pil var. Bozuksa o taraftan ses gelmez." },
            { "Sağ kulaklık", "Sağ tekli kulaklık; içinde hoparlör ve küçük pil var. Bozuksa o taraftan ses gelmez." },
            { "Kalem", "Tablete yazı ve çizim için kalem. Bozuksa ekranda iz bırakmaz." },
            { "Kayış", "Saati bileğe tutan bant. Kopuk ya da yıpranmışsa ilk göze batan kusurdur." },
            { "Kol", "Oyun kolu. Bozuksa tuşlar ya da çubuklar tepki vermez, karakter kendi kendine kayar." },
            { "Disk okuyucu", "Oyun diskini okuyan sürücü. Bozuksa disk takılınca ses yapar ama oyun açılmaz." },
            { "Fan", "Cihazı soğutan pervane. Bozuk ya da tozluysa cihaz aşırı ısınıp kendini kapatır." },
            { "Güç kartı", "Prizden gelen elektriği cihaza dağıtan kart. Bozuksa cihaz hiç açılmaz ya da ısınınca kapanır." },
            { "Sensör", "Önündeki engeli algılayan göz. Bozuksa süpürge duvarları görmez, çarpıp durur." },
            { "Fırça", "Tozu toplayan dönen fırça. Saç dolanmışsa ya da kırıksa süpürge temizlemez." },

            // Ev eşyası
            { "Motor", "Ürünü döndüren ya da çalıştıran güç kaynağı. Bozuksa ses gelir ama hiçbir şey dönmez, ya da hiç ses gelmez." },
            { "Hazne", "Malzemenin ya da suyun konduğu kap. Çatlaksa sızdırır." },
            { "Bıçak", "Blenderın kesici ucu. Körelmişse ya da sıkışmışsa malzemeyi parçalamaz." },
            { "Filtre kolu", "Kahvenin konduğu, makineye takılan kol. Contası bozuksa kenardan sızdırır." },
            { "Pompa", "Suyu basınçla kahveden geçiren parça. Bozuksa makine ses yapar ama kahve akmaz." },
            { "Rezistans", "Elektrikle ısınan tel. Bozuksa ürün çalışır ama ısıtmaz: soğuk kahve, soğuk hava." },
            { "Mandren", "Matkabın ucu tutan başlığı. Sıkışmışsa uç takılmaz ya da çıkmaz." },
            { "Başlık", "Saç kurutmanın hava çıkış ucu. Kırıksa hava dağınık üfler." },
            { "Kablo", "Prizden ürüne akım taşır. Kopuksa ürün hiç çalışmaz; ucuz ve kolay değişir." },
            { "Kapaklar", "Tencere kapakları. Camı çatlak ya da tutacağı kırıksa setin değeri düşer." },
            { "Saplar", "Tencerelerin tutma yerleri. Kırık ya da gevşekse tutulmaz, tehlikelidir." },
            { "Tencere", "Setin ana parçası. Dibi yanık ya da çizikse kaplaması gitmiştir." },

            // Giyim ve aksesuar
            { "Kordon", "Saati bileğe tutan bant. Metal kordonda eksik bakla saati gevşek yapar." },
            { "Kadran", "Saatin yüzü: rakamlar, akrep, yelkovan. Sahtelikte ilk bakılan yer; yazı ve logo eğri olmamalı." },
            { "Mekanizma", "Saati çalıştıran iç makine. Bozuksa saat durur. Orijinal mekanizma saatin asıl değeridir." },
            { "Kutu", "Ürünün orijinal kutusu. Tek başına iş yapmaz ama kutulu ürün daha iyi fiyata gider." },
            { "Bağcık", "Ayakkabı bağcığı. Kopuksa en ucuz değişen parçadır." },
            { "İç etiket", "İçteki marka ve beden etiketi. Sahtecilikte yazı hatası en çok burada yakalanır." },
            { "Saya", "Ayakkabının üst kısmı (kumaş ya da deri). Yırtık ya da lekeliyse görüntüyü bozar." },
            { "Taban", "Ayakkabının altı. Açılmış ya da aşınmışsa ayakkabı giyilmez." },
            { "Toz torbası", "Çantanın saklama torbası. İş yapmaz ama orijinal torba çantanın gerçek olduğunu destekler." },
            { "Metal logo", "Çantanın üstündeki marka logosu. Sahtesi hafif ve soluk olur; alıcılar ilk buna bakar." },
            { "Fermuar", "Açıp kapama yeri. Dişi kaymışsa ya da kopuksa ürün kullanılmaz." },
            { "Astar", "İçteki kumaş kaplama. Yırtıksa içerisi dağınık görünür." },
            { "Gövde", "Çantanın ana derisi. Çizik ve yıpranma değeri en çok düşüren kusurdur." },
            { "Numara", "Formanın sırtındaki oyuncu numarası. Soyulmuşsa forma eski görünür." },
            { "Sponsor baskısı", "Formanın önündeki sponsor yazısı. Çatlak ya da soyuk baskı değeri düşürür." },
            { "Arma", "Kulüp arması. Orijinalde dikişli ve net olur; sahtede yamuk ve bulanık." },
            { "Kumaş", "Ürünün ana kumaşı. Yırtık, leke ya da solma burada görünür." },
            { "Düğmeler", "Kot ceketin metal düğmeleri. Eksikse ceket kapanmaz; orijinalde marka yazar." },
            { "Deri etiket", "Kotun belindeki deri marka etiketi. Sahtecilikte en çok kopyalanan yer." },
            { "Logo nakışı", "Montun üstündeki işlenmiş logo. Sökülmüş ya da bozuk nakış sahte gibi gösterir." },
            { "Dolgu", "Montun içindeki ısı tutan tüy ya da elyaf. Topaklanmışsa mont ısıtmaz." },
        };

        /// <summary>Parçanın açıklaması; listede yoksa genel bir cümle döner.</summary>
        public static string Describe(string partName)
        {
            if (string.IsNullOrEmpty(partName)) return "";
            return Texts.TryGetValue(partName, out string text) ? text : "Bu ürünün bir parçası. Bozuksa ürün tam çalışmaz.";
        }

        /// <summary>Tamirde arızalı parçanın yerine ne takılabileceğini anlatır.</summary>
        public const string ReplaceOptions =
            "Satın al: yeni orijinal parça, güvenli ama para gider.  Stoktan: söktüğün orijinal parça, bedava.  " +
            "Sahte parça: bedava ama ürün 'sahte parçalı' olur, daha ucuza gider.";
    }
}
