<p align="center">
  <img src="docs/logo.svg" width="88" alt="">
</p>

<h1 align="center">GreekReFlow</h1>

<p align="center">
  <b>Γράψατε με το πληκτρολόγιο στη λάθος γλώσσα; Διορθώνεται την ώρα που γράφετε.</b><br>
  <sub>Χωρίς internet · Αμέσως · Χωρίς εγκατάσταση · Ανοιχτός κώδικας</sub>
</p>

<p align="center">
  <a href="https://github.com/Joji228/GreekReFlow/releases/latest/download/GreekReFlow-win-x64.zip"><img src="https://img.shields.io/github/v/release/Joji228/GreekReFlow?style=for-the-badge&logo=windows&logoColor=white&label=%CE%9B%CE%97%CE%A8%CE%97%20%CE%93%CE%99%CE%91%20WINDOWS&color=2563eb" alt="Λήψη του GreekReFlow για Windows"></a>
</p>

<p align="center">
  <img src="docs/hero.svg" width="720" alt="Μικτά ελληνικά και αγγλικά, γραμμένα με το πληκτρολόγιο στη λάθος γλώσσα, διορθώνονται λέξη προς λέξη την ώρα που γράφονται">
</p>

## Λήψη

1. Πατήστε **Λήψη για Windows** πιο πάνω.
2. Αποσυμπιέστε το zip και ανοίξτε το **GreekReFlow.exe**. Χωρίς εγκατάσταση, χωρίς λογαριασμό.
3. Ένας σύντομος οδηγός σας ρωτά τι θέλετε. Μετά μένει στη γωνία της γραμμής εργασιών, ως **α**.

<sub>Αν τα Windows πουν «άγνωστος εκδότης» (το αρχείο δεν έχει ψηφιακή υπογραφή): <b>Περισσότερες πληροφορίες → Εκτέλεση οπωσδήποτε</b>.</sub>

## Τι κάνει

Γράφετε με το πληκτρολόγιο στη λάθος γλώσσα: μόλις τελειώσει η λέξη, διορθώνεται και το πληκτρολόγιο αλλάζει μόνο του. Οι αγγλικές λέξεις μέσα σε ελληνικό κείμενο μένουν αγγλικές.

| Πληκτρολόγιο | Πατάτε | Βγαίνει |
| --- | --- | --- |
| EN | `B;ale to laptop sth f;ortish kai k;ane restart.` | Βάλε το laptop στη φόρτιση και κάνε restart. |
| ΕΛ | `Κάνε μεργε στο βρανψη και στείλε μου το λινκ.` | Κάνε merge στο branch και στείλε μου το link. |
| EN | `E;idew to n;eo post sto Instagram; ;Exei ;hdh 500 likes!` | Είδες το νέο post στο Instagram; Έχει ήδη 500 likes! |
| ΕΛ | `Τηε μεετινγ ισ μοωεδ το Φριδαυ, θα σας ενημερώσω.` | The meeting is moved to Friday, θα σας ενημερώσω. |

**Ή Greeklish:** διαλέξτε το στις ρυθμίσεις και κάθε λέξη γίνεται ελληνική: `Me ektimisi` → Με εκτίμηση.

## Συντομεύσεις

| Πλήκτρα | Τι κάνει |
| --- | --- |
| <kbd>Shift</kbd> + <kbd>Space</kbd> | Ενεργοποίηση / παύση (αλλάζει ή καταργείται στις ρυθμίσεις) |
| <kbd>Shift</kbd> × 2 | Η τελευταία λέξη αλλάζει γλώσσα (ανοίγει στις ρυθμίσεις) |
| <kbd>Backspace</kbd> × 2 | Αναιρεί τη διόρθωση που μόλις έγινε (ανοίγει στις ρυθμίσεις) |
| Κλικ / δεξί κλικ στο **α** | Ρυθμίσεις / γρήγορο μενού |

## Καλό να ξέρετε

- **Ακρίβεια:** σε χιλιάδες πραγματικές προτάσεις, το 99,98% των ελληνικών λέξεων βγαίνει σωστό και το 99,97% των αγγλικών μένει ως έχει.
- **Ιδιωτικότητα:** ό,τι γράφετε δεν φεύγει από τον υπολογιστή και δεν αποθηκεύεται πουθενά. Κωδικοί, e-mail και διευθύνσεις web μένουν όπως είναι.
- **Ενημερώσεις:** ένας έλεγχος τη μέρα (10:00). Η νέα έκδοση εγκαθίσταται μόνο αν πατήσετε **Ενημέρωση**, και μόνο αφού ελεγχθεί. Απενεργοποιείται στις ρυθμίσεις.
- **Ελαφρύ:** ελάχιστη μνήμη, σχεδόν μηδενική CPU. Εφαρμογή στα ελληνικά ή στα αγγλικά (κουμπί **ΕΛ / EN**).

<details>
<summary><b>Για προγραμματιστές</b></summary>

```powershell
dotnet publish src/GreekReFlow -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
dotnet test tests/GreekFlow.Tests
```

Η μηχανή δεν έχει κώδικα για Windows, οπότε τα tests τρέχουν παντού. Οι μετρήσεις σε πραγματικές προτάσεις χρειάζονται τα treebanks του Universal Dependencies (δεν περιλαμβάνονται λόγω άδειας): ορίστε το `GREEKFLOW_CORPUS` σε έναν φάκελο με τα αρχεία `.conllu`. Το κινούμενο σχέδιο φτιάχνεται από την ίδια τη μηχανή: `dotnet run --project tools/hero`.

</details>

## Άδεια

[GPLv3](LICENSE). Συχνότητες λέξεων από το [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (CC BY-SA 4.0). Το γράμμα του εικονιδίου από τη γραμματοσειρά [Inter](https://rsms.me/inter/) (OFL).

## Ευχαριστίες

Το GreekReFlow βασίζεται στο [**GreekFlow**](https://github.com/Tsasa2002/GreekFlow) του **Efstathios Tsasakos**, που δημιούργησε την αρχική εφαρμογή και τη μηχανή Greeklish. Ευχαριστούμε που το έφτιαξε και το μοιράστηκε ως ανοιχτό κώδικα.
