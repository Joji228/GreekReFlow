// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>
    /// Every word the Mac app shows, in Greek and English: the Windows version's texts (Texts.cs), with the Mac's own
    /// words where they differ (menu bar for tray, Mac for PC, TextEdit for Notepad, Option for Alt…).
    /// </summary>
    internal static class L
    {
        /// <summary>English, or Greek; set from the settings and the ΕΛ/EN switch.</summary>
        public static bool English;

        private static string T(string greek, string english) => English ? english : greek;

        // --- General ---
        public static string VersionLine(string version) => T($"Έκδοση {version}", $"Version {version}");
        public static string Close => T("Κλείσιμο", "Close");
        public static string GotIt => T("Εντάξει", "Got it");
        public static string Back => T("Πίσω", "Back");
        public static string Next => T("Επόμενο", "Next");
        public static string Finish => T("Τέλος", "Finish");
        public static string Yes => T("Ναι", "Yes");
        public static string No => T("Όχι", "No");

        // --- Menu bar menu ---
        public static string TurnOn => T("Ενεργοποίηση", "Turn on");
        public static string TurnOff => T("Παύση", "Pause");
        public static string KeepOffIn(string app) => T($"Ανενεργό στο {app}", $"Keep off in {app}");
        public static string MenuSettings => T("Ρυθμίσεις…", "Settings…");
        public static string MenuWelcome => T("Οδηγός έναρξης…", "Welcome guide…");
        public static string MenuHelp => T("Οδηγίες χρήσης…", "How to use…");
        public static string MenuCheckUpdates => T("Έλεγχος για ενημερώσεις", "Check for updates");
        public static string MenuAbout => T("Σχετικά με το GreekReFlow…", "About GreekReFlow…");
        public static string MenuExit => T("Έξοδος", "Quit");
        public static string UpdateTo(string version) => T($"Ενημέρωση σε {version}", $"Update to {version}");
        public static string NeedsPermission => T("⚠︎ Χρειάζεται άδεια Προσβασιμότητας…", "⚠︎ Needs Accessibility permission…");
        public static string NeedsInputMonitoring => T("⚠︎ Χρειάζεται άδεια Παρακολούθησης εισόδου…", "⚠︎ Needs Input Monitoring permission…");
        public static string NoGreekKeyboard => T("⚠︎ Προσθέστε ελληνικό πληκτρολόγιο…", "⚠︎ Add a Greek keyboard…");

        // --- On/off pill ---
        public static string OverlayOn => T("ΕΝΕΡΓΟ", "ON");
        public static string OverlayOff => T("ΠΑΥΣΗ", "PAUSED");
        public static string OverlayUpdated(string version) => T($"ενημερώθηκε στην {version}", $"updated to {version}");
        public static string OverlayUpdating(string version) => T($"ενημέρωση στην {version}…", $"updating to {version}…");
        public static string OverlayAlreadyRunning => T("τρέχει ήδη", "is already running");
        public static string OverlayRunningOff => T("τρέχει, αλλά είναι σε παύση", "is running, but paused");
        public static string OverlayModeKeyboardFix => T("διορθώνει τη γλώσσα πληκτρολογίου", "fixes the keyboard language");
        public static string OverlayModeGreeklish => T("μετατρέπει τα Greeklish σε ελληνικά", "turns Greeklish into Greek");
        public static string OverlayNeedsPermission => T("χρειάζεται άδεια Προσβασιμότητας", "needs Accessibility permission");

        // --- Settings window ---
        public static string SettingsTitle => T("Ρυθμίσεις GreekReFlow", "GreekReFlow settings");
        public static string ModeHeading => T("ΤΙ ΚΑΝΕΙ", "WHAT IT DOES");
        public static string ModeKeyboardFix => T("Διόρθωση γλώσσας πληκτρολογίου", "Fix the keyboard language");
        public static string ModeKeyboardFixDetail => "kalhm;era → καλημέρα, ηελλο → hello";
        public static string ModeGreeklish => T("Greeklish → Ελληνικά", "Greeklish → Greek");
        public static string ModeGreeklishDetail => T("Με αγγλικό πληκτρολόγιο: kalimera → καλημέρα", "On the English keyboard: kalimera → καλημέρα");
        public static string SwitchKeyboard => T("Αλλαγή γλώσσας μετά τη διόρθωση", "Switch the keyboard after a fix");
        public static string SwitchKeyboardDetail => T("Για να γραφτεί σωστά και η επόμενη λέξη.", "So the next word is typed in the right language.");
        public static string QuestionMark => T("Ελληνικό ερωτηματικό: το ? γίνεται ;", "Greek question mark: ? becomes ;");
        public static string QuestionMarkDetail => T("Μετά από λέξη που έγινε ελληνική.", "After a word that became Greek.");
        public static string GeneralHeading => T("ΓΕΝΙΚΑ", "GENERAL");
        public static string StartAtLogin => T("Άνοιγμα κατά τη σύνδεση στο Mac", "Open at login");
        public static string Sounds => T("Ήχος στην ενεργοποίηση και παύση", "Sound when turning on or pausing");
        public static string AutoUpdate => T("Αυτόματος έλεγχος για ενημερώσεις", "Check for updates automatically");
        public static string AutoUpdateDetail => T("Κάθε μέρα στις 10:00 (ώρα Ελλάδας).", "Daily at 10:00, Greek time.");
        public static string CheckNow => T("Έλεγχος τώρα", "Check now");
        public static string LookHeading => T("ΕΜΦΑΝΙΣΗ", "LOOK");
        public static string LookLight => T("Ανοιχτή", "Light");
        public static string LookDark => T("Σκούρα", "Dark");
        public static string LookSystem => T("Όπως το macOS", "Like macOS");
        public static string ListsHeading => T("ΟΙ ΛΙΣΤΕΣ ΣΑΣ", "YOUR LISTS");
        public static string ListsNote => T("Ανοίγουν στο TextEdit, ένα στοιχείο ανά γραμμή.", "They open in TextEdit, one entry per line.");
        public static string KeptWordsLink => T("Λέξεις που δεν αλλάζουν…", "Words kept as typed…");
        public static string ExcludedAppsLink => T("Εφαρμογές χωρίς διόρθωση…", "Apps where it's off…");
        public static string WelcomeGuideLink => T("Οδηγός έναρξης", "Welcome guide");
        public static string HowToUse => T("Οδηγίες χρήσης", "How to use");
        public static string About => T("Σχετικά", "About");
        public static string UninstallLink => T("Απεγκατάσταση…", "Uninstall…");
        public static string UninstallConfirm => T(
            "Να αφαιρεθεί το GreekReFlow από αυτό το Mac;\n\nΘα κλείσει, θα διαγραφούν όλες οι ρυθμίσεις του, οι λίστες λέξεων και εφαρμογών και το άνοιγμα κατά τη σύνδεση, και η εφαρμογή θα μπει στον Κάδο.",
            "Remove GreekReFlow from this Mac?\n\nIt will quit, all its settings, word and app lists and its login item will be deleted, and the app will be moved to the Trash.");
        public static string UninstallPermissionNote => T(
            "Την άδεια Προσβασιμότητας την αφαιρείτε από τις Ρυθμίσεις συστήματος → Απόρρητο και ασφάλεια.",
            "You can remove its Accessibility permission in System Settings → Privacy & Security.");

        // --- On or off, at the top of the settings window ---
        public static string StatusOn => T("Το GreekReFlow είναι ενεργό", "GreekReFlow is on");
        public static string StatusOff => T("Το GreekReFlow είναι σε παύση", "GreekReFlow is paused");
        public static string StatusNoPermission => T("Το GreekReFlow περιμένει άδεια", "GreekReFlow is waiting for permission");
        public static string StatusNoPermissionDetail => T("Δώστε του άδεια στην Προσβασιμότητα (ή «System & App Protection Override») και στην Παρακολούθηση εισόδου για να βλέπει τι γράφετε.", "Allow it under Accessibility (or “System & App Protection Override”) and Input Monitoring so it can see what you type.");
        public static string OpenSettings => T("Άνοιγμα Ρυθμίσεων", "Open Settings");
        public static string StatusOnDetail(string? hotkey) => hotkey != null
            ? T($"Διορθώνει ό,τι γράφετε. Παύση εδώ ή με {hotkey}.", $"Fixing what you type. Pause it here or with {hotkey}.")
            : T("Διορθώνει ό,τι γράφετε. Παύση εδώ ή από το α.", "Fixing what you type. Pause it here or from the α.");
        public static string StatusOffDetail(string? hotkey) => hotkey != null
            ? T($"Δεν διορθώνει τίποτα. Ενεργοποίηση εδώ ή με {hotkey}.", $"Not fixing anything. Turn it on here or with {hotkey}.")
            : T("Δεν διορθώνει τίποτα. Ενεργοποίηση εδώ ή από το α.", "Not fixing anything. Turn it on here or from the α.");
        public static string Pause => T("Παύση", "Pause");

        // --- Shortcuts ---
        public static string ShortcutsHeading => T("ΣΥΝΤΟΜΕΥΣΕΙΣ", "SHORTCUTS");
        public static string ShortcutToggleTitle => T("Ενεργοποίηση / παύση", "Turn on or pause");
        public static string ShortcutToggleDetail => T("Από οποιαδήποτε εφαρμογή. Χωρίς συντόμευση, από το α.", "From any app. With no shortcut, from the α.");
        public static string ShortcutSwapTitle => T("Αλλαγή γλώσσας της τελευταίας λέξης", "Swap the last word's language");
        public static string ShortcutSwapDetail => T("Shift δύο φορές γρήγορα: η λέξη που μόλις γράψατε αλλάζει γλώσσα.", "Shift twice, quickly: the word you just typed changes language.");
        public static string ShortcutSwapOnlyKeyboardFix => T("Μόνο στη διόρθωση γλώσσας πληκτρολογίου.", "Only when fixing the keyboard language.");
        public static string ShortcutUndoTitle => T("Αναίρεση διόρθωσης", "Undo a fix");
        public static string ShortcutUndoDetail => T("Αμέσως μετά από διόρθωση: την αναιρεί, και η λέξη δεν αλλάζει ξανά.",
            "Right after a fix: undoes it, and that word is left alone from then on.");

        // --- The on/off shortcut ---
        public static string HotkeyNone => T("Καμία", "None");
        public static string HotkeyChange => T("Αλλαγή…", "Change…");
        public static string HotkeySet => T("Ορισμός συντόμευσης…", "Set a shortcut…");
        public static string HotkeyRemove => T("Αφαίρεση", "Remove");
        public static string ShortcutOn => T("Ενεργή", "On");
        public static string HotkeyReset(string standard) => T($"Επαναφορά σε {standard}", $"Reset to {standard}");
        public static string HotkeyPress => T("Πατήστε τη νέα συντόμευση…", "Press the new shortcut…");
        public static string HotkeyHowTo => T("Κρατήστε Control, Option, Command ή Shift και πατήστε ένα πλήκτρο. Esc για ακύρωση.",
            "Hold Control, Option, Command or Shift and press a key. Esc to cancel.");
        public static string HotkeyProblemNoModifier => T("Προσθέστε Control, Option, Command ή Shift, για να μην μπερδεύεται με το γράψιμο. (Τα F1–F20 επιτρέπονται και μόνα τους.)",
            "Add Control, Option, Command or Shift, so it doesn't get in the way of typing. (F1–F20 work alone.)");
        public static string HotkeyProblemShiftTyping => T("Το Shift με αυτό το πλήκτρο χρειάζεται για το γράψιμο. Προσθέστε Control ή Command, ή Shift με Space ή με F1–F20.",
            "Shift with that key is used for typing. Add Control or Command, or use Shift with Space or F1–F20.");
        public static string HotkeyProblemOption => T("Το Option μόνο του γράφει ειδικούς χαρακτήρες. Προσθέστε Control ή Command.",
            "Option on its own types special characters. Add Control or Command.");
        public static string HotkeyProblemTaken => T("Αυτή τη χρησιμοποιούν ήδη το macOS και οι περισσότερες εφαρμογές.", "macOS and most apps already use that one.");

        // --- Welcome guide ---
        public static string WelcomeWindowTitle => T("Καλώς ήρθατε στο GreekReFlow", "Welcome to GreekReFlow");
        public static string StepOf(int step, int steps) => T($"Βήμα {step} από {steps}", $"Step {step} of {steps}");
        public static string WelcomeTitle => T("Καλώς ήρθατε", "Welcome");
        public static string WelcomeWhat => T("Γράψατε με το πληκτρολόγιο στη λάθος γλώσσα; Το GreekReFlow το καταλαβαίνει μόλις τελειώσει η λέξη, την ξαναγράφει σωστά και αλλάζει τη γλώσσα για εσάς. Όλα γίνονται στο Mac σας: ό,τι γράφετε δεν φεύγει ποτέ από αυτό.",
            "Typed with the keyboard on the wrong language? GreekReFlow notices as soon as the word ends, retypes it right and switches the keyboard for you. Everything happens on your Mac: what you type never leaves it.");
        public static string WelcomeHowType => T("Πώς γράφετε ελληνικά;", "How do you type Greek?");
        public static string ModeKeyboardFixQuestion => T("Με ελληνικό πληκτρολόγιο, αλλά ξεχνάω να αλλάξω γλώσσα", "Greek keyboard, but I forget to switch it");
        public static string WelcomeKeyboardFixDetail => T("Το kalhm;era γίνεται καλημέρα, το ηελλο γίνεται hello, και η γλώσσα αλλάζει μόνη της.",
            "kalhm;era becomes καλημέρα, ηελλο becomes hello, and the keyboard switches by itself.");
        public static string WelcomeGreeklishDetail => T("Γράφετε kalimera, βγαίνει καλημέρα.", "Type kalimera, get καλημέρα.");
        public static string ModeGreeklishQuestion => T("Greeklish, με αγγλικό πληκτρολόγιο", "Greeklish on the English keyboard");
        public static string WelcomePermissionTitle => T("Άδεια Προσβασιμότητας", "Accessibility permission");
        public static string WelcomePermissionWhat => T(
            "Για να βλέπει τι γράφετε και να διορθώνει λέξεις, το GreekReFlow χρειάζεται την άδεια Προσβασιμότητας του macOS. Ό,τι γράφετε μένει στο Mac σας και δεν αποθηκεύεται πουθενά.",
            "To see what you type and fix words, GreekReFlow needs macOS's Accessibility permission. What you type stays on your Mac and is never stored.");
        public static string WelcomePermissionHow => T(
            "Χρειάζονται δύο διακόπτες στις Ρυθμίσεις συστήματος → Απόρρητο και ασφάλεια:\n1. Προσβασιμότητα (στις νέες εκδόσεις του macOS λέγεται «System & App Protection Override»): πατήστε «Άνοιγμα Ρυθμίσεων», μετά το + κάτω από τη λίστα και διαλέξτε GreekReFlow.\n2. Παρακολούθηση εισόδου: πατήστε ξανά «Άνοιγμα Ρυθμίσεων» και ενεργοποιήστε το GreekReFlow.\nΑν το GreekReFlow υπάρχει ήδη σε μια λίστα από παλιότερη έκδοση, διαλέξτε το και πατήστε − πρώτα και μετά +, γιατί η παλιά καταχώριση δεν ισχύει για τη νέα έκδοση.\nΜόλις δοθούν, το GreekReFlow ξανανοίγει μόνο του.",
            "It takes two switches in System Settings → Privacy & Security:\n1. Accessibility (called “System & App Protection Override” in newer macOS): click Open Settings, then + under the list, and choose GreekReFlow.\n2. Input Monitoring: click Open Settings again and turn GreekReFlow on.\nIf GreekReFlow is already in a list from an older version, select it and click − first, then +, because the old entry doesn't apply to the new version.\nOnce both are on, GreekReFlow restarts by itself.");
        public static string WelcomePermissionWaitingInput => T("✓ Προσβασιμότητα. Περιμένει την Παρακολούθηση εισόδου…", "✓ Accessibility. Waiting for Input Monitoring…");
        public static string WelcomePermissionRestarting => T("✓ Δόθηκαν. Το GreekReFlow ξανανοίγει…", "✓ Granted. GreekReFlow is restarting…");
        public static string WelcomePermissionGranted => T("✓ Η άδεια δόθηκε. Το GreekReFlow δουλεύει.", "✓ Permission granted. GreekReFlow is working.");
        public static string WelcomePermissionWaiting => T("Περιμένει την άδεια…", "Waiting for permission…");
        public static string WelcomeNoGreekKeyboard => T(
            "Δεν βρέθηκε ελληνικό πληκτρολόγιο. Προσθέστε το στις Ρυθμίσεις συστήματος → Πληκτρολόγιο → Πηγές εισαγωγής.",
            "No Greek keyboard was found. Add one in System Settings → Keyboard → Input Sources.");
        public static string WelcomeHotkeyTitle => T("Συντόμευση", "Shortcut");
        public static string WelcomeHotkeyWhat => T("Με μια συντόμευση το ενεργοποιείτε ή το βάζετε σε παύση από όποια εφαρμογή κι αν είστε. Χωρίς συντόμευση, γίνεται από το α πάνω δεξιά.",
            "A shortcut turns it on or pauses it from any app. With no shortcut, use the α at the top right.");
        public static string HotkeyStandard(string keys) => T($"{keys} (προτείνεται)", $"{keys} (recommended)");
        public static string HotkeyOther => T("Άλλη συντόμευση", "Another shortcut");
        public static string HotkeyNoneOption => T("Χωρίς συντόμευση", "No shortcut");
        public static string HotkeyNoneDetail => T("Ενεργοποίηση και παύση μόνο από το α πάνω δεξιά.", "Turn it on or pause it only from the α at the top right.");
        public static string WelcomeShortcutsTitle => T("Οι συντομεύσεις", "Shortcuts");
        public static string WelcomeShortcutsWhat => T("Όλες σε ένα σημείο. Αλλάζουν εδώ ή αργότερα στις Ρυθμίσεις.", "All in one place. Change them here, or later in Settings.");
        public static string WelcomeTrayTitle => T("Θα το βρίσκετε στο α", "You'll find it at the α");
        public static string WelcomeTrayWhat => T("Το GreekReFlow δουλεύει αθόρυβα από το α, πάνω δεξιά στη γραμμή μενού.", "GreekReFlow works quietly from the α, at the top right of the menu bar.");
        public static string WelcomeTrayClick => T("Κλικ στο α: γρήγορο μενού (ενεργοποίηση ή παύση, ρυθμίσεις, ενημερώσεις, οδηγός, έξοδος).", "Click the α: quick menu (turn on or pause, settings, updates, this guide, quit).");
        public static string WelcomeTrayHidden => T("Δεν το βλέπετε; Σε Mac με εγκοπή, τα εικονίδια μπορεί να κρύβονται πίσω της: κρατήστε ⌘ και σύρετε το α πιο δεξιά.", "Can't see it? On a Mac with a notch, icons can hide behind it: hold ⌘ and drag the α further right.");

        // --- How to use and About ---
        public static string HelpTitle => T("Οδηγίες χρήσης", "How to use GreekReFlow");
        public static string HelpSubtitle(string version, bool keyboardFix) => VersionLine(version) + " · " +
            (keyboardFix ? T("διόρθωση γλώσσας πληκτρολογίου", "fixing the keyboard language") : "Greeklish");
        public static string HelpKeyboardFix => T("Γράψτε ελληνικά ή αγγλικά όπως πάντα. Αν το πληκτρολόγιο ήταν στην άλλη γλώσσα, η λέξη ξαναγράφεται σωστά μόλις πατήσετε Space, Return ή σημείο στίξης, και η γλώσσα αλλάζει για εσάς.",
            "Type in Greek or English as usual. If the keyboard was on the other language, the word is retyped right when you press Space, Return or punctuation, and the keyboard is switched for you.");
        public static string HelpGreeklish => T("Αφήστε το πληκτρολόγιο στα αγγλικά και γράψτε. Κάθε λέξη γίνεται ελληνική μόλις πατήσετε Space, Return ή σημείο στίξης.",
            "Keep your keyboard on English and type. Each word turns Greek when you press Space, Return or punctuation.");
        public static string HelpClickAlpha => T("Κλικ στο α", "Click the α");
        public static string HelpGreekKeyboard => T("Ελληνικό πληκτρολόγιο (το GreekReFlow κάνει παύση)", "Greek keyboard (GreekReFlow pauses)");
        public static string HelpKeyboardFixNote(string? hotkey) =>
            T("Κωδικοί: τα πεδία κωδικών του macOS δεν φτάνουν ποτέ στο GreekReFlow. Ό,τι γράφετε σε κενό πεδίο και τελειώνει με Return ή Tab μένει όπως είναι, όπως και λέξεις με αριθμούς, e-mail και διευθύνσεις.",
              "Passwords: macOS never lets GreekReFlow see password boxes. What you type into an empty box and end with Return or Tab is left alone, and so are words with numbers and e-mail or web addresses.") +
            (hotkey != null ? T($" Για σιγουριά, πατήστε πρώτα {hotkey}.", $" To be sure, press {hotkey} first.") : "") + "\n" +
            T("Ό,τι γράφετε δεν φεύγει ποτέ από το Mac σας. Ρυθμίσεις: κλικ στο α.", "Your typing never leaves your Mac. Settings: click the α in the menu bar.");
        public static string HelpGreeklishNote => T("Αγγλικές λέξεις και ονόματα μένουν όπως είναι. Ό,τι γράφετε δεν φεύγει ποτέ από το Mac σας.\nΡυθμίσεις: κλικ στο α.",
            "English words and names are left alone. Your typing never leaves your Mac.\nSettings: click the α in the menu bar.");
        public static string HelpSwitchKeyboard => T("Αλλαγή πληκτρολογίου (Control+Space ή 🌐)", "Switch keyboard (Control+Space or 🌐)");
        public static string AboutWhat => T("Διορθώνει λέξεις που γράφτηκαν με το πληκτρολόγιο στη λάθος γλώσσα (ελληνικά ή αγγλικά) και μπορεί να μετατρέπει τα Greeklish σε ελληνικά. Όλα γίνονται στο Mac σας.",
            "Fixes words typed with the keyboard on the wrong language (Greek or English), and can turn Greeklish into Greek. Everything happens on your Mac.");
        public static string AboutCredits => T(
            "Από τον Joji228, με βάση το GreekFlow του Ευστάθιου Τσασάκου.\nΗ έκδοση για Mac βασίζεται εξ ολοκλήρου στον κώδικα του Joji228. Όλα τα credits ανήκουν σε εκείνον.\nΣυχνότητες λέξεων: FrequencyWords του Hermit Dave (CC BY-SA 4.0).\n\n© 2026 Efstathios Tsasakos and contributors.\nΕλεύθερο λογισμικό υπό την άδεια GNU GPL v3. Παρέχεται χωρίς καμία εγγύηση.",
            "Made by Joji228, building on GreekFlow by Efstathios Tsasakos.\nThe Mac version is built entirely on Joji228's code. All credit goes to him.\nWord frequencies: FrequencyWords by Hermit Dave (CC BY-SA 4.0).\n\n© 2026 Efstathios Tsasakos and contributors.\nFree software under the GNU GPL v3. It comes with no warranty.");
        public static string AboutProjectPage => T("Σελίδα του έργου", "Project page");
        public static string AboutWhatsNew => T("Τι άλλαξε", "What's new");
        public static string AboutLicense => T("Άδεια χρήσης", "License");

        // --- Updates ---
        public static string UpdateWindowTitle => T("Νέα έκδοση GreekReFlow", "GreekReFlow update");
        public static string UpdateHeadline(string version) => T($"Βγήκε η έκδοση {version}", $"Version {version} is out");
        public static string UpdateYouHave(string version) => T($"Έχετε την {version}.", $"You have {version}.");
        public static string UpdateWhatsNew => T("Τι άλλαξε", "What's new");
        public static string UpdateNoNotes => T("Δείτε τη σελίδα της έκδοσης για λεπτομέρειες.", "See the release page for details.");
        public static string UpdateHow => T("Η νέα έκδοση κατεβαίνει, ελέγχεται και αντικαθιστά την τωρινή σε λίγα δευτερόλεπτα. Μετά το GreekReFlow ξανανοίγει μόνο του. Ίσως χρειαστεί να δώσετε ξανά τις άδειες: στις δύο λίστες διαλέξτε το GreekReFlow, πατήστε − και μετά +.",
            "The new version is downloaded, checked and put in place of this one in a few seconds. Then GreekReFlow restarts by itself. You may need to allow it again: in both lists select GreekReFlow, click − and then +.");
        public static string UpdateDownloadPage => T("ή κατεβάστε τη νέα έκδοση με το χέρι", "or download it yourself");
        public static string UpdateNow => T("Ενημέρωση", "Update");
        public static string UpdateLater => T("Αργότερα", "Later");
        public static string UpdateSkip => T("Παράλειψη αυτής της έκδοσης", "Skip this version");
        public static string UpdateLatest(string version) => T($"Έχετε την πιο πρόσφατη έκδοση, {version}.", $"You have the latest version, {version}.");
        public static string UpdateCheckFailed(string reason) => T($"Δεν ήταν δυνατή η σύνδεση με το GitHub για έλεγχο ενημερώσεων.\n\n{reason}",
            $"Couldn't reach GitHub to check for updates.\n\n{reason}");
        public static string UpdateFailed(string reason) => T($"Το GreekReFlow δεν μπόρεσε να ενημερωθεί.\n\n{reason}\n\nΝα ανοίξει η σελίδα λήψης για ενημέρωση με το χέρι;",
            $"GreekReFlow couldn't update itself.\n\n{reason}\n\nOpen the download page to update by hand?");
        public static string UpdateErrorDamaged => T("Το αρχείο κατέβηκε χαλασμένο. Δοκιμάστε ξανά.", "The download was damaged. Please try again.");
        public static string UpdateErrorTimeout => T("Η λήψη άργησε πολύ και σταμάτησε. Δοκιμάστε ξανά αργότερα.", "The download took too long and was stopped. Please try again later.");
        public static string UpdateErrorReadOnly(string folder) => T($"Δεν επιτρέπεται η αλλαγή αρχείων στον φάκελο {folder}, οπότε η ενημέρωση δεν μπορεί να γίνει από εδώ.",
            $"Files in {folder} can't be changed, so the update can't be done from here.");
        public static string UpdateErrorNoApp => T("Η λήψη δεν περιέχει GreekReFlow.app.", "The download has no GreekReFlow.app in it.");
        public static string UpdateErrorNotBundle => T("Το GreekReFlow δεν τρέχει από GreekReFlow.app, οπότε δεν μπορεί να ενημερωθεί μόνο του.", "GreekReFlow isn't running from GreekReFlow.app, so it can't update itself.");

        // --- Errors ---
        public static string ErrorEmptyDictionaries => T("Τα λεξικά μέσα στο GreekReFlow είναι άδεια.", "The dictionaries inside GreekReFlow are empty.");
        public static string ErrorLoading(string problem) => T($"Το GreekReFlow δεν μπόρεσε να φορτώσει τα λεξικά του, οπότε δεν μπορεί να λειτουργήσει.\n\n{problem}\n\nΔοκιμάστε να κατεβάσετε ξανά το GreekReFlow.",
            $"GreekReFlow couldn't load its dictionaries, so it can't run.\n\n{problem}\n\nTry downloading GreekReFlow again.");

        // --- The list files (written once, when a file is created) ---
        public static string KeptWordsHeader => T(
            "# Λέξεις που το GreekReFlow αφήνει όπως γράφτηκαν, μία ανά γραμμή.\n" +
            "# Αν είναι ενεργή η «Αναίρεση διόρθωσης» (Delete × 2), μια λέξη μπαίνει εδώ όταν αναιρείτε τη διόρθωσή της.\n" +
            "# Σβήστε μια γραμμή για να διορθώνεται ξανά αυτή η λέξη.\n",
            "# Words GreekReFlow leaves as typed, one per line.\n" +
            "# With \"Undo a fix\" (Delete × 2) on, a word is added here when you undo its fix.\n" +
            "# Delete a line to let GreekReFlow convert that word again.\n");
        public static string ExcludedAppsHeader => T(
            "# Εφαρμογές όπου το GreekReFlow μένει ανενεργό, μία ανά γραμμή: το όνομα της εφαρμογής ή το bundle id της.\n" +
            "# Υπάρχει και το «Ανενεργό στο…» στο μενού του α. Ισχύει μόλις αλλάξετε εφαρμογή. Για παράδειγμα:\n" +
            "# Terminal\n# com.microsoft.VSCode\n# KeePassXC\n",
            "# Apps where GreekReFlow stays off, one per line: the app's name or its bundle id.\n" +
            "# You can also use \"Keep off in…\" in the α menu. Changes apply when you switch apps. For example:\n" +
            "# Terminal\n# com.microsoft.VSCode\n# KeePassXC\n");
    }
}
