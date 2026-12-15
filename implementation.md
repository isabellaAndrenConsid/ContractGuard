# Implementation: samarbetet med agenten

## 1. Vad identifierade agenten?

Agenten analyserade först och planerade därefter designen och letade efter sådant som skulle kunna bli teknisk skuld. Det här var de viktigaste riskerna:

| Identifierad risk | Varför det är ett problem | Läge nu |
|---|---|---|
| Ändringar utan regel kan försvinna tyst | Användaren tror att "inga ändringar" betyder "säkert" | Ändringar som upptäcks men saknar regel visas som potentiellt brytande. Rapporten anger vad som inte kontrolleras |
| Mina regler saknade vanliga brytande ändringar | En ny obligatorisk parameter skulle inte rapporteras | Två regler tillagda |
| Dubblerad logik för request och response | Fel rättas på ett ställe men inte på det andra | En gemensam jämförelse för båda |
| Scheman som refererar till sig själva | Jämförelsen kan fastna i en oändlig loop | Varje schemapar jämförs bara en gång |
| Ospecificerad .NET-version och inaktuellt paketnamn | Olika miljöer och en onödig migrering senare | .NET 10 och aktuella paket |
| Begränsat utrymme i localStorage | Sparad data kan gå förlorad | Tydligt fel, och befintlig data behålls |
| Uppladdade filer går inte att lita på | Krascher eller oönskade nätverksanrop | Fel fångas, och externa filer hämtas aldrig |
| Webbplatser på samma `github.io`-adress delar localStorage | Andra sidor på adressen kan läsa sparade kontrakt | Inte åtgärdat, blir aktuellt vid en driftsättning |

Den första risken är viktigast, eftersom hela verktyget bygger på att man kan lita på rapporten.

## 2. Vad ville agenten göra som jag stoppade, och varför?

### En för stor plan
Agentens första plan innehöll sex "nödvändiga" ändringar, med färdiga klasser, lagringsformat och nya regler. Då fanns det ännu ingen fungerande app.

Jag godkände den inte. I stället frågade jag om allt verkligen behövdes, om vi gjorde projektet onödigt komplext och vilka antaganden som saknade stöd i min projektbeskrivning. Agenten höll med om att planen var för omfattande och tog fram en enklare, där mycket fick vänta tills det behövdes.

### Driftsättning för tidigt
Även i den nya planen räknade agenten driftsättning till GitHub Pages som nödvändig. Min beskrivning sa visserligen att det skulle göras tidigt, men jag ville först ha en app som fungerade lokalt och hade tester.

När agenten senare ändå började förbereda driftsättningen avbröt jag igen. Då gick det bara att skapa kontrakt och ladda upp filer, medan själva jämförelsen saknades. Jag sa åt agenten att inte driftsätta förrän jag säger till, och den byggde jämförelsen i stället.

### Commit
Agenten föreslog att arbetet skulle committas. Jag svarade att det inte behövdes och bad den fortsätta med nästa steg.

### Slutsats
Agenten lade stor vikt vid framtida problem, medan jag ville få kärnfunktionen på plats först. Planen blev enklare och bättre av att jag ifrågasatte den i stället för att godkänna den direkt.

## 3. Vad missade agenten?

### Upptäckt och rättat under arbetet
- **Den missade information i min beskrivning.** Agenten påstod att det inte framgick var inläsningen av specifikationer hörde hemma, men det stod i `CLAUDE.md`.
- **Den förutsåg inte problem i min datormiljö.** Privata NuGet-källor på datorn stoppade installationen av paket, så projektet fick en egen `nuget.config`.
- **Ett paket hade en känd allvarlig sårbarhet.** Det följde med projektmallen och upptäcktes först vid bygget. En uppdatering löste det.
- **Den gissade fel om prestanda.** Ett extremt test tog 47 sekunder, och agentens första förklaring stämde inte. Efter mätning och förbättring tog samma test cirka 20 sekunder.

### Brister som finns kvar
- Lagringen och gränssnittet saknar automatiska tester. Testerna i projektet täcker inläsningen och jämförelsen.
- Verktyget har bara testats med exempelfiler och genererade filer, inte med specifikationer från riktiga API:er.
- Stora specifikationer tar lång tid, och sidan svarar inte under tiden.
- Fält markerade som `readOnly` eller `writeOnly` hanteras inte, vilket kan ge falska varningar.
- Borttagna enum-värden i svar räknas alltid som brytande enligt min regel, trots att det ofta är ofarligt för den som använder API:et.
- Samma ändring visas flera gånger om flera endpoints använder samma schema.

## 4. Är projektet körbart efter implementationen?

**Ja, projektet går att köra lokalt.** 


