export default function DataCredibilityPage() {
  return (
    <section className="static-page" aria-labelledby="credibility-heading">
      <div className="page-heading">
        <h1 id="credibility-heading">Adatok hitelessége</h1>
        <p>
          Az alkalmazás egy egyetemi szakdolgozat részeként készült.
          A kimutatások valós forrásokra támaszkodó, mesterségesen előállított
          mérési adatok feldolgozását mutatják be.
        </p>
      </div>
      <div className="static-page__content">
        <h2>Honnan származnak az adatok?</h2>
        <p>
          A fejlesztés során nem állt rendelkezésre hozzáférés a rendőrségi kamerák
          és drónok eredeti mérési állományaihoz. Az egyedi mérési események ezért
          szimulációval készültek. A diagramokon szereplő eseményeket nem lehet
          tényleges rendőrségi intézkedésekként vagy megtörtént balesetekként
          értelmezni.
        </p>
        <p>
          Az adatgenerálás alapját a vizsgált eszközök nyilvános műszaki leírásai,
          a Központi Statisztikai Hivatal (KSH) és a police.hu által közölt
          statisztikák, valamint nyilvánosan elérhető földrajzi adatok adták.
          Ezek a források a modellezéshez szolgáltattak támpontokat;
          az egyes mérési rekordok ettől még mesterségesek.
        </p>

        <h2>Mi épül valós forrásokra?</h2>
        <p>
          A járműmárkák előfordulási arányainak kialakításához magyarországi
          járműállomány-statisztikák szolgáltak alapul. A szabályszegések
          modellezésénél nyilvános rendőrségi kimutatások adtak kiindulópontot.
          A fix ellenőrzési pontok helyszínei és koordinátái a rendőrség közzétett
          adataira támaszkodnak, a földrajzi háttérhez pedig Magyarország
          közigazgatási határait tartalmazó nyilvános térképi állomány is
          felhasználásra került.
        </p>
        <p>
          Egy valós helyszín szerepeltetése azonban nem jelenti azt, hogy az ott
          megjelenített mérés valóban megtörtént. Ugyanígy egy országos
          statisztikai arány követése sem igazolja az egyes generált események
          helyét, idejét vagy körülményeit.
        </p>

        <h2>Mely adatok készültek mesterségesen?</h2>
        <p>
          A mérési eseményeken túl a forrásadatokban szereplő rendszámok,
          tulajdonosi nevek és szolgálati jelvényszámok is generált értékek.
          A járőrök szolgálati helyhez rendelése, valamint az áthelyezhető kamerák
          rendőrkapitányságok közötti elosztása szintén modellezett kapcsolat.
          Ezek valós személyekkel, járművekkel vagy szolgálati beosztásokkal való
          esetleges egyezése véletlen.
        </p>
        <p>
          Ahol nem volt elérhető részletes adat, ott becslések és előre
          meghatározott eloszlások segítették az adatgenerálást. Ez lehetővé teszi
          egy összetett adathalmaz bemutatását, de nem garantálja, hogy minden
          területi és időbeli mintázat megfelel a valóságnak.
        </p>

        <h2>Mire használhatók a kimutatások?</h2>
        <p>
          A diagramok és térképek azt szemléltetik, hogyan lehet mérési adatokat
          szűrni, csoportosítani és összehasonlítani. A megjelenített számok
          az alkalmazás adathalmazára és az aktuális beállításokra vonatkoznak.
          A rendszer nem teljes forgalomszámlálást mutat be, ezért a tárolt
          szabályszegésekből a közlekedők egészére vonatkozó szabályszegési arány
          sem határozható meg.
        </p>
        <p>
          Az eredményekből önmagukban nem állapítható meg, melyik vármegye
          közlekedése veszélyesebb, vagy hol szabálytalanabbak a járművezetők.
          Ehhez valós, megfelelő lefedettségű mérési adatokra és további
          háttérinformációkra lenne szükség. Az alkalmazás elsődleges célja
          az adatfeldolgozás és a vizualizáció lehetőségeinek bemutatása.
        </p>
      </div>
    </section>
  );
}
