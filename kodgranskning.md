# Kodgranskning


> Granska kodbasen mot de arkitekturprinciper jag definierat i CLAUDE.md. Var bryter koden mot principerna? Var är den i linje med dem? Ge konkreta filreferenser.

## Svar från Claude Code

Grundarkitekturen följer dina principer: Core är fristående från Blazor, och all lagring går genom `ContractStore`. De tydligaste brotten är att en del affärslogik ligger i Blazor-komponenter och att appen på två ställen tyst utelämnar information. Jag bekräftade båda de tysta felen i webbläsaren och har inte ändrat någon kod.

### Här bryter koden mot principerna

#### Allvarligast: användaren får fel bild
**1. En uppladdning kan försvinna utan felmeddelande**
- **Princip:** "Handle … errors gracefully. Show clear error messages"
- **Var:** [ContractStore.cs:38-39](src/ContractGuard.Web/Services/ContractStore.cs#L38-L39)
- Om kontraktet har tagits bort i en annan flik hoppar `?.` över versionen, men allt ser ut att ha lyckats. Jag testade: filen försvann utan något fel.

**2. Vissa ändringar missas, och rapporten säger något annat**
- **Princip:** "Clearly document which types of changes are supported"
- **Var:** [SchemaComparer.cs:170-188](src/ContractGuard.Core/Comparison/SchemaComparer.cs#L170-L188) och [ComparisonReport.razor:44-46](src/ContractGuard.Web/Components/ComparisonReport.razor#L44-L46)
- Rapporten säger att ändrade gränser ("limits") visas, men `maxProperties` från 1 till 5 gav "No changes were found". Även `patternProperties` och `not` missas, utan att stå under "Not checked".

#### Medel: logik på fel plats
**3. Affärslogik i Blazor-komponenter**
- **Princip:** "Keep business logic out of `.razor` files"
- [ContractCard.razor:110-124](src/ContractGuard.Web/Components/ContractCard.razor#L110-L124) avgör om en fil är giltig och skapar versionen. Storleksgränsen finns också där, på [rad 59](src/ContractGuard.Web/Components/ContractCard.razor#L59).
- [VersionComparison.razor:76-88](src/ContractGuard.Web/Components/VersionComparison.razor#L76-L88) läser in båda dokumenten och startar jämförelsen.
- Testprojektet täcker bara Core, så den här logiken är otestad.

**4. Regeln för vad som klassas hur är utspridd**
- **Princip:** "Keep responsibilities clearly separated"
- [SchemaComparer.cs:156-166](src/ContractGuard.Core/Comparison/SchemaComparer.cs#L156-L166) avgör själv om det finns en regel, trots att det är uppgiften för [ChangeClassifier.cs:29-44](src/ContractGuard.Core/Comparison/ChangeClassifier.cs#L29-L44).

**5. En regel saknar test**
- **Princip:** "Each implemented comparison rule should have corresponding test cases"
- Att en hel request body läggs till, tas bort eller blir obligatorisk hanteras i [ContractComparer.cs:111](src/ContractGuard.Core/Comparison/ContractComparer.cs#L111), men [testerna](tests/ContractGuard.Core.Tests/ContractComparerTests.cs) täcker bara parametrar och egenskaper.

#### Mindre: på gränsen
- **Klasser och metoder med flera uppgifter:**
  - [ContractCard.razor](src/ContractGuard.Web/Components/ContractCard.razor) sköter visning, filläsning, validering och borttagning.
  - [SchemaComparer.cs](src/ContractGuard.Core/Comparison/SchemaComparer.cs) (241 rader) både hittar ändringar och formulerar texterna.
  - [Home.razor:43-58](src/ContractGuard.Web/Pages/Home.razor#L43-L58) kör en åtgärd, laddar om data och hanterar fel i samma metod.
- **En modell med tre roller:** [Contract.cs](src/ContractGuard.Core/Models/Contract.cs) är datamodell, lagringsformat och formulärmodell. Namnreglerna kontrolleras bara i formuläret, inte när [ContractStore.cs:32](src/ContractGuard.Web/Services/ContractStore.cs#L32) sparar.
- **Oväntade fel vid jämförelse fångas inte:** om något kraschar på [VersionComparison.razor:72](src/ContractGuard.Web/Components/VersionComparison.razor#L72) fastnar knappen på "Comparing…". Jag lyckades inte framkalla en krasch, så detta är en risk och inte ett bekräftat fel.

### Här följer koden principerna

| Princip | Belägg |
|---|---|
| Jämförelseregler i Core | [ContractComparer.cs](src/ContractGuard.Core/Comparison/ContractComparer.cs), [SchemaComparer.cs](src/ContractGuard.Core/Comparison/SchemaComparer.cs) och [ChangeClassifier.cs](src/ContractGuard.Core/Comparison/ChangeClassifier.cs) |
| Core är oberoende av Blazor | [ContractGuard.Core.csproj:9-12](src/ContractGuard.Core/ContractGuard.Core.csproj#L9-L12) har bara OpenAPI-paketen |
| All lagring via `ContractStore` | localStorage anropas bara på [rad 19](src/ContractGuard.Web/Services/ContractStore.cs#L19) och [rad 55](src/ContractGuard.Web/Services/ContractStore.cs#L55). Komponenten använder bara JavaScript för [bekräftelserutan](src/ContractGuard.Web/Components/ContractCard.razor#L142) |
| Ingen egen parser | [SpecificationReader.cs:21](src/ContractGuard.Core/SpecificationReader.cs#L21) använder Microsoft.OpenApi |
| Ogiltiga filer ger tydliga fel | [SpecificationReader.cs:14-60](src/ContractGuard.Core/SpecificationReader.cs#L14-L60) |
| Upptäckta ändringar utan regel räknas inte som säkra | [ChangeClassifier.cs:42-43](src/ContractGuard.Core/Comparison/ChangeClassifier.cs#L42-L43) |
| Enkelhet, ingen global state | Inga interface eller föränderliga statiska fält. Den enda egna tjänsten registreras i [Program.cs:10](src/ContractGuard.Web/Program.cs#L10) |
| Tester av reglerna | Reglerna för egenskaper testas i båda riktningarna: [ContractComparerTests.cs:76-86](tests/ContractGuard.Core.Tests/ContractComparerTests.cs#L76-L86) |

### Rekommenderad ordning
1. **Rätta punkt 1 och 2**, eftersom de ger användaren fel bild. Båda är små ändringar.
2. **Lägg till testet i punkt 5.**
3. **Flytta logiken i punkt 3 till Core**, så att den kan testas, och rätta punkt 4 samtidigt.

---


> Gå igenom kodbasen och leta efter: hårdkodade hemligheter eller uppgifter, saknad inputvalidering, injection-risker (SQL, kommando, path traversal), känsliga data i loggar, och osäkra standardvärden. Lista varje fynd med filnamn och radnummer.

## Svar från Claude Code om säkerhet

Jag hittade **inga hårdkodade hemligheter och inga fungerande injection-attacker**. Däremot finns ett bekräftat fel i inputvalideringen: skadad data i webbläsarens lagring kan krascha appen. Jag har inte ändrat eller committat något.

### Fynd

| # | Allvar | Fil och rad | Problem |
|---|---|---|---|
| 1 | Medel | [ContractStore.cs:20](src/ContractGuard.Web/Services/ContractStore.cs#L20) | Sparad data läses in utan att innehållet kontrolleras |
| 2 | Medel vid publicering, annars låg | [ContractStore.cs:60](src/ContractGuard.Web/Services/ContractStore.cs#L60) | Specifikationer sparas okrypterade i localStorage |
| 3 | Låg | [index.html:4-15](src/ContractGuard.Web/wwwroot/index.html#L4-L15) | Content Security Policy (CSP) saknas |
| 4 | Låg | [ContractStore.cs:32-33](src/ContractGuard.Web/Services/ContractStore.cs#L32-L33) | Namnreglerna kontrolleras bara i formuläret |
| 5 | Låg | [SpecificationReader.cs:31](src/ContractGuard.Core/SpecificationReader.cs#L31), [49](src/ContractGuard.Core/SpecificationReader.cs#L49) och [63](src/ContractGuard.Core/SpecificationReader.cs#L63) | Bibliotekets felmeddelanden visas direkt för användaren |
| 6 | Låg | [ContractGuard.Core.csproj:10-11](src/ContractGuard.Core/ContractGuard.Core.csproj#L10-L11) och [ContractGuard.Web.csproj:13-14](src/ContractGuard.Web/ContractGuard.Web.csproj#L13-L14) | Ingen låsfil för paketen |

**1. Skadad lagring kraschar appen (bekräftat).** Ogiltig JSON ger ett tydligt fel, men JSON som är giltig med fel innehåll gör det inte. `[null]`, `"Versions": null` och två kontrakt med samma id gav alla "An unhandled error has occurred". Användaren måste då rensa webbplatsens data och förlorar sina kontrakt. Det kräver att någon eller något har ändrat lagringen.

**2. Okrypterad lagring.** Lokalt är risken liten. På `github.io` kan andra webbplatser på samma adress läsa specifikationerna, som kan beskriva interna API:er. [Home.razor:9](src/ContractGuard.Web/Pages/Home.razor#L9) varnar inte för det.

**3. Ingen CSP.** Det är ett extra skydd om en XSS-brist skulle uppstå senare. Det bör läggas till före en publicering.

**4. Namnregler.** Det är ingen brist i dag, eftersom formuläret är enda vägen in. Det blir det om kontrakt kan skapas på fler sätt.

**5. Felmeddelanden.** De visas bara för den som själv laddade upp filen och går inte till någon server eller logg.

**6. Låsfil.** Indirekta paket kan få andra versioner i ett senare bygge. Inga av dagens paket har kända sårbarheter.

### Kontrollerat utan fynd

| Område | Resultat |
|---|---|
| Hemligheter | Inga i filerna. En sökning i Git-historiken efter vanliga mönster gav inte heller något |
| SQL- och kommandoinjection | Koden använder varken databas eller systemkommandon |
| Path traversal | Filnamnet används bara som text ([ContractCard.razor:80-84](src/ContractGuard.Web/Components/ContractCard.razor#L80-L84)). `../../a…` visades utan att något hände |
| XSS | Script i namn, filnamn, version, sökväg och egenskapsnamn visades som text och kördes inte |
| Skadliga filer | Djupt nästlade filer och "YAML-bomber" avvisades. Filer över 1 MB stoppas på [rad 92](src/ContractGuard.Web/Components/ContractCard.razor#L92) |
| Externa anrop | Avstängt på [SpecificationReader.cs:38](src/ContractGuard.Core/SpecificationReader.cs#L38). Inga anrop gjordes under testet |
| Känsliga data i loggar | Appens egen kod loggar ingenting |
| Utvecklingsinställningar | HTTP och `Development` i [launchSettings.json:9-11](src/ContractGuard.Web/Properties/launchSettings.json#L9-L11) gäller bara lokalt |

---


> Identifiera: funktioner som gör mer än en sak, otydlig namngivning (variabler, funktioner, klasser), saknad felhantering för externa anrop, och kod som är svår att läsa utan kommentarer. Lista de fem allvarligaste problemen.

## Svar från Claude Code om kodkvalitet

Jag har granskat all C#- och Razor-kod utan att ändra något. Allvarligast är att jämförelsen saknar felhantering: en viss sorts felaktig fil **kraschar appen**. De andra fyra problemen gör koden svårare att förstå och ändra, men ger inga fel i dag.

**Rättelse:** i kodgranskningen skrev jag att jag inte lyckades framkalla en krasch på [VersionComparison.razor:72](src/ContractGuard.Web/Components/VersionComparison.razor#L72). Det har jag gjort nu, så det är ett bekräftat fel.

### De fem allvarligaste problemen

#### 1. Jämförelsen saknar felhantering (hög)
**Kategori:** saknad felhantering för externa anrop
**Var:** [VersionComparison.razor:66-74](src/ContractGuard.Web/Components/VersionComparison.razor#L66-L74) och [SchemaComparer.cs:256-257](src/ContractGuard.Core/Comparison/SchemaComparer.cs#L256-L257)

OpenAPI-biblioteket kastar ett fel när två scheman bara pekar på varandra (A → B → A). Filen godkänns vid uppladdning, men jämförelsen kraschar. Jag testade i webbläsaren: knappen fastnar på "Comparing…" och användaren ser bara "An unhandled error has occurred".

#### 2. `CompareRequired` har ett dolt beroende (medel)
**Kategori:** svår att läsa
**Var:** [SchemaComparer.cs:99-155](src/ContractGuard.Core/Comparison/SchemaComparer.cs#L99-L155)

`CompareProperties` och `CompareRequired` delar på ansvaret för obligatoriska egenskaper, och båda räknar ut vilka som är nya och borttagna. Ändras den ena utan den andra kan en ändring rapporteras dubbelt eller missas. Bara en kommentar förklarar sambandet.

#### 3. `RunAsync` gör för mycket och har ett intetsägande namn (medel)
**Kategori:** gör mer än en sak, otydligt namn
**Var:** [Home.razor:40-58](src/ContractGuard.Web/Pages/Home.razor#L40-L58)

Metoden kör en åtgärd, laddar om kontrakten, hanterar fel, uppdaterar sidan och returnerar om det lyckades. Vid start anropas den med en tom åtgärd, bara för att ladda kontrakten. Namnet säger inget om detta.

#### 4. `AddVersionAsync` gör mer än namnet säger (medel)
**Kategori:** gör mer än en sak, otydliga namn
**Var:** [ContractCard.razor:77-124](src/ContractGuard.Web/Components/ContractCard.razor#L77-L124)

- Metoden på rad 110 läser och validerar filen, sätter felmeddelanden, skapar versionen och skickar den vidare.
- Den har samma namn som metoden som faktiskt sparar, [ContractStore.cs:41](src/ContractGuard.Web/Services/ContractStore.cs#L41).
- `failedFileName` får sitt värde på rad 80, innan något har misslyckats.

#### 5. Flera namn i jämförelsen är missvisande (låg till medel)
**Kategori:** otydlig namngivning

| Namn | Problem |
|---|---|
| [`ComparePatternProperties`](src/ContractGuard.Core/Comparison/SchemaComparer.cs#L199) och [`CompareCombination`](src/ContractGuard.Core/Comparison/SchemaComparer.cs#L213) | Lägger mest scheman i kö. Själva jämförelsen sker senare |
| [`place`](src/ContractGuard.Core/Comparison/SchemaComparer.cs#L11) och `location` | Betyder nästan samma sak men används för olika saker |
| [`ComparePresence`](src/ContractGuard.Core/Comparison/ContractComparer.cs#L121) | Kontrollerar också om något är obligatoriskt |
| [`ChangeKind.Other`](src/ContractGuard.Core/Comparison/ChangeClassifier.cs#L17) | Betyder "saknar regel", som metoden `AddWithoutRule` |

### Det som fungerar bra
- **Felhantering på andra ställen:** anrop till localStorage, filläsning och inläsning av specifikationer fångar fel och ger tydliga meddelanden.
- **Läsbarhet:** de flesta metoder är korta, och kommentarerna förklarar oftast varför något görs.

### Rekommendation
Rätta **punkt 1 nu**, eftersom det är det enda som drabbar användaren. Cirkulära referenser bör hanteras i Core med ett test, och jämförelsen bör alltid återställa knappen och visa ett fel. Punkt 3 och 4 är små ändringar. Punkt 2 och 5 kan vänta tills du ändå ändrar i jämförelsen.



