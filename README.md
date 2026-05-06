# OpravaDbf

Konzolová aplikácia pre **.NET Framework 4.8**, ktorá opravuje hlavičku poškodenej Visual FoxPro DBF tabuľky pomocou prázdnej nepoškodenej tabuľky s rovnakou štruktúrou.

## Použitie

```cmd
OpravaDbf.exe <poskodeny.dbf> <prazdny_neposkodeny.dbf>
```

Parametre:

1. `poskodeny.dbf` - DBF súbor, ktorý nie je možné otvoriť vo Visual FoxPro.
2. `prazdny_neposkodeny.dbf` - prázdny DBF súbor s rovnakou štruktúrou polí, ktorý poslúži ako zdroj správnej hlavičky.

Program pred úpravou automaticky vytvorí zálohu poškodeného súboru vo formáte:

```text
<nazov suboru>.bak.<yyyyMMddHHmmss>
```

## Ako oprava funguje

- načíta hlavičku z prázdnej nepoškodenej tabuľky,
- skontroluje, že vzorová tabuľka je prázdna,
- skopíruje hlavičku zo vzorového súboru do poškodeného DBF súboru,
- vypočíta počet záznamov podľa veľkosti dátovej časti poškodeného súboru a dĺžky záznamu zo vzorového súboru,
- zapíše vypočítaný počet záznamov a aktuálny dátum poslednej zmeny do opravenej hlavičky.

> Dôležité: vzorový DBF súbor musí mať rovnakú štruktúru polí ako poškodený súbor. Inak nebude dĺžka hlavičky a dĺžka záznamu zodpovedať dátam v poškodenom súbore.
