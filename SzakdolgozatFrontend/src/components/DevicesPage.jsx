export default function DevicesPage() {
  return (
    <section className="static-page" aria-labelledby="devices-heading">
      <div className="page-heading">
        <h1 id="devices-heading">Mérőeszközök bemutatása</h1>
        <p>
          Hogyan lesz egy elhaladó autóból mérési adat, és hogyan segíthet egy drón
          a baleseti helyszínelésben? Az alábbiakban az alkalmazásban modellezett
          eszközök valós működését mutatjuk be.
        </p>
      </div>
      <div className="static-page__content">
        <section className="device-section">
          <div>
        <h2>ARH CAM-S1 – sebességmérés lézerrel</h2>
        <p>
          Az ARH CAM-S1 egy hordozható sebességmérő kamera, amely például az út
          mellett, állványra helyezve használható. A mérés előtt a kezelő beállítja
          a készülék helyzetét, a megfigyelt útszakaszt és a sebességhatárt.
          A kamera ezután a beállított területen közlekedő járműveket figyeli.
        </p>
        <p>
          A készülék rövid, szabad szemmel nem látható lézerimpulzusokat küld
          a jármű felé. A fény visszaverődik az autóról, és visszajut a mérőeszközbe.
          Az oda-vissza út idejéből kiszámítható, milyen messze van a jármű.
          A berendezés ezt gyors egymásutánban megismétli: abból, hogy a távolság
          mennyit változott az eltelt idő alatt, meghatározza az autó sebességét.
        </p>
        <p>
          A méréshez kamerakép és automatikusan felismert rendszám is társulhat.
          Így a sebességadat összekapcsolható az érintett járművel, a mérés idejével
          és helyével. A rögzített esemény adatai központi feldolgozásra továbbíthatók.
        </p>
        <p>
          Forrás: <a href="https://adaptiverecognition.com/app/uploads/DOC/Cameras/S1_ANPR_Camera_for_Portable_Speed_Traffic_Enforcement/S1_ANPR_Camera_Consolidation/S1_User_Manual.pdf">Adaptive Recognition – S1 használati kézikönyv</a>.
        </p>
          </div>
          <figure className="device-section__figure">
            <img src="/images/ARH_CAM-S1.jpg" alt="Állványra helyezett ARH CAM-S1 sebességmérő kamera az út mellett" width="960" height="555" />
            <figcaption>ARH CAM-S1 hordozható sebességmérő kamera.</figcaption>
          </figure>
        </section>

        <section className="device-section">
          <div>
        <h2>VÉDA – kamerák és mérőeszközök hálózata</h2>
        <p>
          A VÉDA egy közlekedésellenőrző hálózat, amelyhez rögzített helyen működő
          és áthelyezhető ellenőrzési pontok is tartoznak. Az utak fölött látható
          VÉDA-kapuk a fix telepítésű pontok közé tartoznak, míg a CAM-S1 a rendszer
          hordozható eszközei között kap szerepet.
        </p>
        <p>
          A fix pontokon radaros sebességmérés is működik. A radar rádióhullámokat
          bocsát ki, és a mozgó járműről visszaverődő jel változásából számítja ki
          a sebességet. Ez a Doppler-hatás: hasonló jelenség miatt halljuk más
          hangmagasságúnak a közeledő, majd távolodó mentő szirénáját.
          A sebességmérést kamerák egészítik ki, amelyek a járművet és a rendszámát
          rögzítik.
        </p>
        <p>
          Az áthaladásról így több összetartozó adat keletkezik: például időpont,
          helyszín, sebesség és felvétel. A rendszer további szabályszegések
          dokumentálását is támogatja, a helyszín kialakításától és a beállításoktól
          függően. Az adatokat a KAFIR nevű központi feldolgozó rendszer fogadja,
          ahol a rögzített események további feldolgozása történik.
        </p>
        <p>
          Források: <a href="https://www.police.hu/hu/a-rendorsegrol/europai-tamogatasok/operativ-programok/veda-kozuti-intelligens-kamerahalozat">Rendőrség – a VÉDA bemutatása</a>,{" "}
          <a href="https://adaptiverecognition.com/app/uploads/DOC/Cameras/3rd_Generation_Cameras/freewaycam3_usermanual.pdf">Adaptive Recognition – kamerák és radaros mérés</a>.
        </p>
          </div>
          <figure className="device-section__figure">
            <img src="/images/VÉDA_ellenőrző_pont_az_üzembe_helyezés_napján_a_10-es_főút_solymári_szakaszán.JPG" alt="Úttest fölé szerelt VÉDA-kamerák és tartószerkezetük" width="1280" height="960" loading="lazy" />
            <figcaption>Fix telepítésű VÉDA-ellenőrzési pont.</figcaption>
          </figure>
        </section>

        <section className="device-section">
          <div>
        <h2>DJI Mini 3 Pro – baleseti helyszínelés a levegőből</h2>
        <p>
          A szakdolgozatban bemutatott DJI Mini 3 Pro kamerás drón a baleseti
          helyszínek dokumentálását szemlélteti. A levegőből jól áttekinthető
          a járművek elhelyezkedése, az úttest és a környező terület.
          A drón ebben a folyamatban fényképeket készít, amelyekből később
          számítógépen végezhetők mérések.
        </p>
        <p>
          A kezelő több nézőpontból, egymást részben átfedő képeken rögzíti
          a helyszínt. A felvételeket ezután egy erre alkalmas program dolgozza fel.
          Megkeresi a különböző képeken is látható közös részleteket, és ezekből
          állítja össze a helyszín térbeli modelljét. Ezt az eljárást nevezik
          fotogrammetriának: hétköznapi megfogalmazásban fényképekből történő
          térbeli rekonstrukciónak.
        </p>
        <p>
          A megfelelően elkészített és méretezett modellen a szakértő például
          a járművek közötti távolságot vagy egy féknyom hosszát is megmérheti.
          A baleset előtti sebesség meghatározásához további adatokra és szakértői
          elemzésre lehet szükség. A végeredmény pontosságát a képek minősége,
          átfedése és a feldolgozás módja is befolyásolja.
        </p>
        <p>
          Forrás: <a href="https://kreszvaltozas.hu/magazin/helyszinelo-dronok/">ORFK–OBB – Helyszínelő drónok</a>.
        </p>
          </div>
          <figure className="device-section__figure">
            <img src="/images/dji mini.jpg" alt="Repülő DJI Mini 3 Pro drón, elöl kamerával" width="1170" height="647" loading="lazy" />
            <figcaption>DJI Mini 3 Pro kamerás drón.</figcaption>
          </figure>
        </section>
      </div>
    </section>
  );
}
