<p align="center">
  <img src="docs/screenshot/icona.png" alt="Icona di SizePlus" width="180">
</p>

<h1 align="center">SizePlus</h1>

<p align="center">
  Trova i file più pesanti del PC e ti dice quali puoi eliminare senza danneggiarlo, con spiegazioni, quarantena di 30 giorni e ricerca dei file doppi.
  SizePlus lavora affiancato a Treesize per un controllo più preciso e specifico, altrimenti può funzionare anche senza.
</p>

<p align="center">
  <a href="https://github.com/Lucytek/sizeplus/releases"><img src="https://img.shields.io/github/v/release/Lucytek/sizeplus?label=Scarica&include_prereleases&logo=github" alt="Scarica"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows" alt="Windows 10 e 11">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet" alt=".NET Framework 4.8">
  <a href="LICENSE"><img src="https://img.shields.io/badge/licenza-MIT-green" alt="Licenza MIT"></a>
</p>

<p align="center">
  <a href="#cosa-fa">Cosa fa</a> ·
  <a href="#scaricarlo">Scaricarlo</a> ·
  <a href="#come-giudica-i-file">Come giudica i file</a> ·
  <a href="#sicurezza">Sicurezza</a> ·
  <a href="#compilarlo-dal-codice">Compilarlo</a> ·
  <a href="#segnalare-un-problema">Segnalare un problema</a> ·
  <a href="#licenza">Licenza</a> ·
  <a href="#english">🇬🇧 English</a>
</p>

![Scheda Analisi](docs/screenshot/analisi.png)

> ⚠️ **Versione di prova (beta).** Ha molti controlli di sicurezza, ma è giovane: comincia da qualcosa di piccolo, come la cache grafica, e tieni una copia dei file importanti.

## Cosa fa

Il disco è pieno, ma non sai cosa si può cancellare? I programmi come TreeSize mostrano **quanto pesano** i file. SizePlus ti spiega anche **che cosa sono** e **cosa succede se li elimini**.

- **Analisi:** una mappa a colori e un elenco dei file più pesanti, con la spiegazione di ognuno.
- **Funziona con TreeSize:** se è aperto, SizePlus analizza lo stesso disco o la stessa cartella. Non è obbligatorio averlo.
- **Quarantena:** i file dubbi si mettono da parte per 30 giorni. Se qualcosa smette di funzionare, li ripristini con un clic.
- **File doppi:** trova le copie identiche da 10 MB in su e ti fa scegliere quale tenere.
- **Cosa è cresciuto:** confronta due analisi e mostra quali cartelle sono aumentate.
- **Registro:** tiene traccia di ogni operazione e dice se si può recuperare.

| File doppi | Cosa è cresciuto | Quarantena |
|---|---|---|
| ![File doppi](docs/screenshot/doppi.png) | ![Cosa è cresciuto](docs/screenshot/crescita.png) | ![Quarantena](docs/screenshot/quarantena.png) |

*Le schermate usano file inventati, solo di esempio.*

## Scaricarlo

1. Vai nella pagina [**Releases**](https://github.com/Lucytek/sizeplus/releases) e scarica `SizePlus.exe`.
2. Fai doppio clic e conferma la richiesta di Windows. **Non serve installarlo**, ma servono i permessi di amministratore per leggere tutte le cartelle.
3. Al primo avvio Windows potrebbe dire *"Windows ha protetto il PC"*: il programma non ha una firma digitale a pagamento. Clicca **Ulteriori informazioni → Esegui comunque**.
4. Scegli un disco e premi **Analizza**. L'analisi legge soltanto: non elimina nulla.

Serve .NET Framework 4.8, già incluso in Windows 11 e nelle versioni aggiornate di Windows 10.

## Come giudica i file

| Giudizio | Cosa significa | Esempi |
|---|---|---|
| 🟢 **Sicuro** | Basso rischio: file che si ricreano o si riscaricano da soli. | Cache dei browser e della scheda video, file temporanei vecchi, aggiornamenti già scaricati |
| 🟡 **Da valutare** | Decidi tu, dopo aver letto la spiegazione. | Video, archivi, giochi, Cestino, Windows.old |
| 🔴 **Non toccare** | Bloccato: SizePlus non lo elimina. | Windows, programmi installati, driver, memoria virtuale |

I file che SizePlus **non riconosce** non diventano mai "Sicuro". Per questi mostra degli indizi (posizione, firma, tipo reale, se sono in uso) e propone la quarantena.

## Sicurezza

- **Niente parte da solo:** ogni eliminazione la scegli e la confermi tu.
- **Ricontrollo:** prima di agire SizePlus verifica di nuovo ogni elemento e salta i file in uso o cambiati.
- **Copie verificate:** un file messo in quarantena su un altro disco viene riletto e confrontato prima di togliere l'originale.
- **Attenzione:** cache e file temporanei vengono eliminati subito e non si recuperano. I file personali e i doppi vanno invece nel Cestino.
- **Niente Internet:** SizePlus non si collega a nulla e non invia dati. Registro e impostazioni restano sul PC, in `%ProgramData%\PuliziaDisco`.

## Compilarlo dal codice

Non serve scaricare nulla: basta il compilatore già incluso in .NET Framework 4.8.

```powershell
powershell -ExecutionPolicy Bypass -File .\costruisci.ps1
```

Crea `SizePlus.exe` nella stessa cartella. Il codice è in `src/`:

| File | Ruolo |
|---|---|
| `Programma.cs` | Avvio del programma |
| `Finestra.xaml`, `Finestra.cs` | Finestra principale; ogni scheda ha il suo file `Finestra.*.cs` |
| `Scansione.cs` | Misura file e cartelle, senza modificare nulla |
| `Giudice*.cs` | Giudizio sui file: criteri generali, cartelle note (`.Regole`), indizi sui file sconosciuti (`.Indizi`) |
| `Elemento.cs` | Un elemento trovato, con il giudizio e la spiegazione |
| `Protezione.cs` | Percorsi che non si possono toccare in nessun caso |
| `Azioni*.cs` | Tutte le operazioni che modificano il disco, quarantena compresa |
| `Doppi.cs`, `Storico.cs` | File doppi e confronto tra due analisi |
| `Deposito.cs` | Cartella dati del programma |
| `Pc.cs`, `TreeSize.cs`, `Nativo.cs` | Informazioni sul PC, percorso aperto in TreeSize, funzioni di Windows |
| `Prove*.cs` | Prove automatiche, escluse dal programma finale |

## Segnalare un problema

Apri una [segnalazione](https://github.com/Lucytek/sizeplus/issues) scrivendo la versione di Windows, cosa stavi facendo e cosa è successo. Prima di allegare una schermata, controlla che non mostri nomi di file privati.

## Licenza

[MIT](LICENSE) © 2026 Lucytek. Il programma è fornito "così com'è", senza garanzie.

SizePlus non è collegato né approvato da JAM Software (TreeSize) o Microsoft. I nomi citati appartengono ai rispettivi proprietari.

---

<a name="english"></a>

## English

**Find the largest files on your PC and learn which ones you can delete without breaking it.** For Windows 10 and 11. The interface is in Italian.

- **Clear verdicts:** safe, up to you, or do not touch, each with an explanation. Unknown files are never marked safe.
- **Works with TreeSize:** if it's open, SizePlus scans the same location. TreeSize is optional.
- **30-day quarantine** for doubtful files, with one-click restore.
- **Duplicate finder** and **folder growth** between two scans.
- **Nothing is automatic:** you choose and confirm every deletion. No Internet connection, no data sent.

**Download** `SizePlus.exe` from [Releases](https://github.com/Lucytek/sizeplus/releases) and run it: no installation needed, but it asks for administrator rights. If Windows SmartScreen appears, click *More info → Run anyway* (the app is not code-signed).

⚠️ Beta: start small and back up important files. MIT licensed, provided "as is". Not affiliated with JAM Software or Microsoft.

---

Sviluppato da [Lucytek](https://github.com/Lucytek).
