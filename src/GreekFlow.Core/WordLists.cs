// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>Hand-curated word lists that steer the conversion.</summary>
    internal static class WordLists
    {
        /// <summary>
        /// Greeklish words that also appear in the English frequency list (e.g. "to", "me", "pote")
        /// and must therefore not be treated as English.
        /// </summary>
        public static readonly HashSet<string> FalseEnglish = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
                "th", "o", "h", "i", "to", "ta", "tis", "ths", "ton", "twn", "tous", "toys",
                "sto", "sta", "sti", "stin", "stis", "stous", "stou", "stwn",
                "ena", "enas", "mia", "enan", "enos", "mias",
                "ego", "egw", "esy", "esi", "aftos", "autos", "afti", "auti", "afto", "auto",
                "emeis", "emis", "eseis", "esis", "aftoi", "autoi", "aftes", "autes", "afta", "auta",
                "mou", "moy", "sou", "soy", "tou", "toy", "mas", "sas",
                "me", "se", "tin", "thn",
                "pou", "poy", "oti", "pws", "pos", "giati", "gt", "ean", "an", "ama",
                "kai", "ke", "ki", "alla", "ma", "oute", "oyte", "ite", "eite", "omos", "omws",
                "apo", "gia", "pros", "mexri", "mehri", "anti", "meta", "prin", "xwris", "xoris",
                "san", "ws", "os", "kathos", "kathws", "efoson", "epeidi", "epidhi", "afou", "afoy",
                "kathe", "kaue", "allo", "allos", "alli", "alloi", "alles", "kapoios", "kapoia", "kapoio",
                "kaneis", "kanenas", "kamia", "kanena", "tipota", "tipote", "kati", "oso", "osa", "osoi",
                "idio", "idios", "idia", "idioi", "monos", "moni", "mono", "oloi", "oles", "ola", "olo", "olos", "oli",

                "na", "tha", "8a", "den", "dn", "min", "mhn", "oxi", "nai", "ne",
                "tora", "twra", "tote", "pote", "panta", "synexeia", "sinexeia", "syxna", "sixna",
                "edo", "edw", "ekei", "eki", "mesa", "ekso", "exw", "pano", "panw", "kato", "katw",
                "mprosta", "piso", "pisw", "dipla", "konta", "makria", "makrya",
                "kala", "kalws", "kalos", "asxima", "grigora", "arga", "sigoura", "sigoyra",
                "isos", "isws", "mallon", "malon", "akoma", "akomi", "idi", "hdh", "molis",
                "poly", "poli", "polla", "polloi", "polles", "ligo", "liga", "ligoi", "liges",
                "arketa", "katholou", "katholoy", "teleios", "telios", "telika", "ontws", "ontos",
                "episis", "epishs", "pantws", "pantos", "toulaxiston", "toulahiston", "para", "poli",

                "eimai", "ime", "eisai", "ise", "einai", "ine", "eimaste", "imaste", "eiste", "iste", "imoun", "itane", "itan",
                "exo", "exw", "exeis", "exis", "exei", "exi", "exoume", "exete", "exoun", "eixa", "eixe",
                "kano", "kanw", "kaneis", "kanis", "kanei", "kani", "kanoume", "kanete", "kanoun", "ekana", "ekane",
                "pao", "paw", "pas", "paei", "pai", "pame", "pate", "pane", "piga", "pige", "pigame",
                "erxomai", "erxesai", "erxetai", "erxomaste", "erxeste", "erxontai", "irtha", "irthe", "irthame",
                "thelo", "thelw", "theleis", "thelis", "thelei", "theli", "theloume", "thelete", "theloun", "ithela", "ithele",
                "mporo", "mporw", "mporeis", "mporis", "mporei", "mpori", "mporoume", "mporeite", "mporoun", "mporousa",
                "prepei", "prepi", "eprepe",
                "xero", "xerw", "xereis", "xeris", "xerei", "xeri", "xeroume", "xerete", "xeroun", "ixera",
                "ksero", "kserw", "ksereis", "kseris", "kserei", "kseri", "kseroume", "kserete", "kseroun",
                "leo", "lew", "les", "leei", "lei", "leme", "lete", "lene", "eipa", "eipe", "eipame",
                "vlepo", "vlepw", "vlepeis", "vlepis", "vlepei", "vlepi", "vlepoume", "vlepete", "vlepoun", "eida", "eide",
                "akouo", "akouw", "akous", "akouei", "akoume", "akoute", "akoune", "akousa", "akouse",
                "pino", "pinw", "pineis", "pinis", "pinei", "pini", "pinoume", "pio", "piw", "pieis", "piei", "pioume",
                "troo", "trww", "tros", "trwei", "troei", "trome", "trote", "trone", "efaga", "efage",
                "perno", "pairno", "pairnw", "pairneis", "pairnei", "pairnoume", "pira", "pire",
                "dino", "dinw", "dineis", "dinei", "dinoume", "doso", "dosw", "dose", "edosa", "edose",
                "meno", "menw", "meneis", "menei", "menoume", "emeina", "emeine",
                "fevgo", "fevgw", "fevgeis", "fevgei", "fevgoume", "efyga", "efige",
                "vrisko", "vriskw", "vriskeis", "vriskei", "vriskoume", "vrika", "vrike",
                "katalavaino", "katalava", "katalaves", "katalave",
                "thymamai", "thimamai", "thymasai", "thymatai", "thymithika",
                "xehnao", "xexnao", "xexasa", "xexases", "xexase",
                "agapo", "agapw", "agapas", "agapaei", "agapame", "agapisa",
                "doulevo", "doulevw", "douleveis", "doulevei", "doulevoume",
                "paizo", "paizw", "paizeis", "paizei", "paizoume", "epaixa",
                "grafo", "grafw", "grafeis", "grafei", "grafoume", "egrapsa",
                "diavazo", "diavazw", "diavazeis", "diavazei", "diavazoume",
                "milao", "milaw", "milas", "milaei", "milame", "milate", "milane", "milisa",
                "rotao", "rotaw", "rotas", "rotaei", "rotame", "rotisa",
                "apantao", "apantaw", "apantas", "apantaei", "apantame", "apantisa",
                "perimeno", "perimenw", "perimeneis", "perimenei", "perimenoume", "perimene",
                "stelnw", "stelno", "stelneis", "stelnei", "stelnoume", "esteila", "estila",
                "ferno", "fernw", "ferneis", "fernei", "fernoume", "efere", "fera",
                "afino", "afinw", "afineis", "afinei", "afinoume", "afise", "afisa",
                "arxizo", "arxizw", "arxizeis", "arxizei", "arxizoume", "arxise",
                "teleiono", "teleiwnw", "teleioneis", "teleionei", "teleiose", "teleiwse",
                "ginetai", "ginontai", "egine", "eginan", "ginei", "ginomai",

                "kalimera", "kalispera", "kalinyxta", "kalinixta", "geia", "xairete",
                "euxaristw", "efxaristo", "efxaristw", "parakalw", "parakalo",
                "sygnomi", "signomi", "syggnomi", "signwmi", "sori",
                "entaxei", "entaksi", "teleia", "oraia", "wraia", "bravo", "mpravo",
                "re", "vre", "mwre", "more", "ela", "elate", "ante", "opa",
                "ti", "poso", "posa", "poios", "poia", "poio", "poioi", "poies",

                "simera", "shmera", "xthes", "xtes", "avrio", "ayrio", "methavrio", "proxthes",
                "proi", "prwi", "mesimeri", "apogevma", "vrady", "vradi", "nyxta", "nixta",
                "deftera", "deytera", "triti", "trith", "tetarti", "tetarth", "pempti", "pempth",
                "paraskevi", "paraskevh", "savvato", "sabbato", "kyriaki", "kiriakh",
                "xronos", "xronia", "minas", "mines", "evdomada", "vdomada", "mera", "meres", "ora", "wra", "ores", "lepto", "lepta",
                "miden", "dyo", "dio", "tria", "treis", "tessera", "pente", "exi", "eksi",
                "epta", "efta", "oxto", "okto", "ennea", "ennia", "deka", "ekato", "xilia",

                "petra", "petres", "papas", "pappas", "mana", "mama", "mpampas", "pateras", "mitera", "mhtera",
                "soma", "swma", "aima", "ema", "matia", "mati", "xeri", "xeria", "podi", "podia", "kefali",
                "drama", "thema", "tema", "klima", "kyma", "kima", "vima", "bhma", "stoma", "xroma", "xrwma",
                "onoma", "onomata", "gramma", "grammata", "programma", "provlima", "systima", "sistima",
                "eros", "erotas", "erwtas", "echo", "hxw", "ixo", "chaos", "xaos", "logos", "pathos", "ethos", "ithos",
                "cosmos", "kosmos", "stigma", "dogma", "trauma", "travma", "schema", "sxima", "pragma", "pragmata",
                "iris", "aura", "avra", "idea", "idees", "mania", "fovia", "foria", "agonia", "armonia",
                "alpha", "alfa", "vita", "gamma", "gama", "delta", "epsilon", "zeta", "zita", "thita",
                "iota", "giota", "kappa", "kapa", "lambda", "lamda", "sigma", "tau", "taf", "omega",
                "file", "kane", "thee", "kali", "kafe", "kafes", "nero", "psomi", "fagito", "kreas", "psari", "salata", "tyri", "gala",
                "krasi", "mpira", "ouzo", "tsipouro", "glyko", "pagoto", "frouto", "ntomata", "patata",
                "spiti", "douleia", "sxoleio", "panepistimio", "grafeio", "magazi", "trapeza", "nosokomeio",
                "dromos", "plateia", "poli", "xwrio", "xorio", "nisi", "thalassa", "vouno", "paralia",
                "athina", "thessaloniki", "patra", "irakleio", "larisa", "volos", "kriti", "ellada", "kypros",
                "anthropos", "anthropoi", "anthropous", "anuropous", "antras", "gynaika", "paidi", "paidia", "filos", "fili", "filoi", "files",
                "ilios", "hlios", "feggari", "asteri", "ouranos", "oyranos", "aeras", "vroxi", "xioni", "fotia",
                "portokalada", "lemonada", "sokolata", "tsai", "milo", "portokali", "mpanana", "karpouzi",
                "trapezi", "karekla", "krevati", "porta", "parathyro", "toixos", "patoma", "tavani", "kleidi", "klidi",
                "autokinito", "aftokinito", "amaksi", "amaxi", "moto", "podilato", "leoforeio", "treno", "ploio", "aeroplano"
        };

        /// <summary>
        /// Swear words and slang of everyday chat. Most are in the word lists already; these make sure the
        /// common ones and their forms are, since subtitles (where the frequencies come from) spell few of them.
        /// </summary>
        public static readonly string[] SlangGreek =
        {
            "μαλάκας", "μαλάκα", "μαλάκες", "μαλάκω", "μαλακία", "μαλακίες", "μαλακισμένος", "μαλακισμένη",
            "μαλακισμένε", "μαλακισμένοι", "μαλακισμένα", "παλιομαλάκα", "παλιομαλάκας", "γαμώτο", "γαμώ", "γαμάτο",
            "γαμημένο", "γαμημένη", "γαμημένε", "γαμιόλη", "γαμιόλης", "σκατά", "σκατό", "σκατόψυχε", "σκατόψυχος",
            "καριόλη", "καριόλα", "καριόλης", "καριόλες", "μουνί", "μουνάρα", "μουνόπανο", "πουτάνα", "πούστη",
            "πούστης", "πούστικο", "παλιοπούστη", "αρχίδια", "αρχίδι", "κωλόπαιδο", "κωλόπαιδα", "κωλόφαρδος",
            "κωλόφαρδε", "κωλοπετσωμένος", "κωλοπετσωμένε", "βλάκας", "βλάκα", "βλαμμένος", "βλαμμένε",
            "ηλίθιος", "ηλίθιε", "κόπανε", "κόπανος", "κερατά", "τσούλα", "ρεμάλι",
        };

        /// <summary>
        /// Everyday Greek words that are always in the dictionary, even if el.txt lacks them.
        /// </summary>
        public static readonly string[] CoreGreekWords =
        {
                "το", "τα", "τη", "την", "της", "του", "τον", "των", "τους", "τις", "οι", "ο", "η",
                "ένα", "ένας", "μία", "μια", "έναν", "ενός", "μιας",
                "εγώ", "εσύ", "αυτός", "αυτή", "αυτό", "εμείς", "εσείς", "αυτοί", "αυτές", "αυτά",
                "μου", "σου", "μας", "σας", "με", "σε", "τον",
                "που", "ότι", "πως", "πώς", "γιατί", "εάν", "αν", "άμα",
                "και", "κι", "αλλά", "μα", "ούτε", "είτε", "όμως",
                "από", "για", "προς", "μέχρι", "αντί", "μετά", "πριν", "χωρίς",
                "σαν", "ως", "καθώς", "εφόσον", "επειδή", "αφού",
                "κάθε", "άλλο", "άλλος", "άλλη", "άλλα", "άλλοι", "άλλες", "κάποιος", "κάποια", "κάποιο",
                "κανείς", "κανένας", "καμία", "κανένα", "τίποτα", "κάτι", "όσο", "όσα", "όσοι",
                "ίδιο", "ίδιος", "ίδια", "ίδιοι", "μόνος", "μόνη", "μόνο", "όλοι", "όλες", "όλα", "όλο", "όλος", "όλη",
                "να", "θα", "δεν", "μην", "μη", "όχι", "ναι", "ή",
                "τώρα", "τότε", "πότε", "πάντα", "συνέχεια", "συχνά",
                "εδώ", "εκεί", "μέσα", "έξω", "πάνω", "κάτω", "μπροστά", "πίσω", "δίπλα", "κοντά", "μακριά",
                "καλά", "καλώς", "καλός", "άσχημα", "γρήγορα", "αργά", "σίγουρα",
                "ίσως", "μάλλον", "ακόμα", "ήδη", "μόλις", "πολύ", "πολλά", "πολλοί", "πολλές", "λίγο", "λίγα",
                "είναι", "είμαι", "είσαι", "είμαστε", "είστε", "ήταν", "ήμουν",
                "έχω", "έχεις", "έχει", "έχουμε", "έχετε", "έχουν", "είχα", "είχε",
                "κάνω", "κάνεις", "κάνει", "κάνουμε", "κάνετε", "κάνουν", "έκανα", "έκανε",
                "πάω", "πας", "πάει", "πάμε", "πάτε", "πάνε", "πήγα", "πήγε",
                "θέλω", "θέλεις", "θέλει", "θέλουμε", "θέλετε", "θέλουν", "ήθελα",
                "μπορώ", "μπορείς", "μπορεί", "μπορούμε", "μπορείτε", "μπορούν",
                "πρέπει", "ξέρω", "ξέρεις", "ξέρει", "ξέρουμε", "ξέρετε", "ξέρουν",
                "λέω", "λες", "λέει", "λέμε", "λέτε", "λένε", "είπα", "είπε",
                "βλέπω", "βλέπεις", "βλέπει", "βλέπουμε", "βλέπετε", "βλέπουν", "είδα",
                "πίνω", "πίνεις", "πίνει", "πίνουμε", "πιω", "πιεις", "πιει", "πιούμε",
                "τρώω", "τρως", "τρώει", "τρώμε", "τρώτε", "τρώνε", "έφαγα",
                "στο", "στα", "στη", "στην", "στις", "στους", "στου", "στων",
                "καλημέρα", "καλησπέρα", "καληνύχτα", "γεια", "ευχαριστώ", "παρακαλώ", "συγγνώμη", "εντάξει", "ωραία", "μπράβο",
                "σήμερα", "χθες", "αύριο", "πρωί", "μεσημέρι", "απόγευμα", "βράδυ", "νύχτα",
                "καφέ", "καφές", "νερό", "ψωμί", "φαγητό", "κρέας", "ψάρι", "σαλάτα", "τυρί", "γάλα", "κρασί", "μπύρα", "ούζο",
                "σπίτι", "δουλειά", "σχολείο", "γραφείο", "μαγαζί", "δρόμος", "πλατεία", "πόλη", "χωριό", "νησί", "θάλασσα",
                "άνθρωπος", "άνθρωποι", "ανθρώπους", "ανθρώπων", "άντρας", "γυναίκα", "παιδί", "παιδιά", "φίλος", "φίλοι", "φίλους"
        };

        /// <summary>
        /// Internet, tech and chat words missing from the subtitle-based English list. Without
        /// this they were transliterated letter by letter ("xd" → χδ, "github" → γιθυβ, "pdf" → πδφ).
        /// Words that are also common Greeklish (e.g. "os" for ως, "exe" for έχε, "ios" for ιός)
        /// are deliberately left out.
        /// </summary>
        public static readonly string[] ExtraEnglish =
        {
            // chat
            "xd", "lol", "lmao", "lmfao", "rofl", "omg", "wtf", "brb", "btw", "idk", "imo", "imho", "tbh",
            "irl", "afaik", "fyi", "asap", "pls", "plz", "thx", "thnx", "np", "gg", "wp", "ez", "ok", "okay",
            // web and files
            "www", "http", "https", "html", "css", "js", "json", "xml", "yaml", "sql", "api", "url", "uri",
            "pdf", "png", "jpg", "jpeg", "gif", "svg", "mp3", "mp4", "wav", "zip", "rar", "dll", "docx", "xlsx", "pptx",
            // hardware and software
            "usb", "hdmi", "wifi", "gpu", "cpu", "ssd", "hdd", "ram", "ui", "ux", "app", "apps", "dev", "devops",
            "github", "gitlab", "git", "npm", "pip", "localhost", "admin", "login", "logout", "signup", "username",
            "password", "laptop", "pc", "online", "offline",
            // services
            "gmail", "hotmail", "outlook", "yahoo", "viber", "whatsapp", "messenger", "skype", "discord", "slack",
            "zoom", "teams", "tiktok", "instagram", "insta", "facebook", "fb", "twitter", "youtube", "netflix",
            "spotify", "google", "iphone", "ipad", "android",
            // everyday borrowings
            "email", "covid", "crypto", "bitcoin", "emoji", "selfie", "link", "post", "story", "like", "likes", "chat", "cv",
        };

        /// <summary>
        /// English words Greeks write in Latin letters in the middle of Greek ("Είδες το post;", "Κάνε unmute"): work,
        /// phone and social words, shops and games. Typed on the Greek keyboard they come out as English even where
        /// a rare Greek spelling of the same loanword exists (ποστ, μονιτορ, σαλε).
        /// </summary>
        public static readonly string[] EverydayEnglish =
        {
            // work
            "post", "posts", "sale", "sales", "monitor", "hackathon", "mute", "unmute", "meeting", "meetings", "call",
            "calls", "standup", "sprint", "deadline", "deadlines", "task", "tasks", "bug", "bugs", "feature", "release",
            "deploy", "build", "branch", "merge", "commit", "push", "pull", "request", "review", "code", "coding",
            "developer", "designer", "manager", "team", "lead", "startup", "business", "marketing", "budget", "offer",
            "deal", "client", "report", "reports", "presentation", "slides", "drive", "cloud", "upload", "upgrade",
            "install", "profile", "settings", "site", "website", "blog", "vlog", "remote", "hybrid", "freelance",
            "freelancer", "intern", "internship", "onboarding", "workshop", "webinar", "brainstorming", "laptop",
            // phone and devices
            "router", "modem", "bluetooth", "charger", "cable", "keyboard", "screen", "tablet", "smartphone",
            "smartwatch", "airpods", "headphones", "mic", "webcam", "gadget", "playstation", "xbox", "nintendo",
            // social
            "video", "videos", "reel", "reels", "stories", "follow", "followers", "unfollow", "block", "unblock",
            "tag", "hashtag", "trending", "viral", "influencer", "playlist", "podcast", "stream", "streamer",
            "giveaway", "gaming", "gamer", "lag", "ping", "meme", "memes", "crush", "ghosting", "cringe", "vibe",
            "vibes", "mood", "chill",
            // shops, food, going out
            "shop", "shopping", "delivery", "order", "cart", "checkout", "discount", "coupon", "voucher", "brand",
            "outfit", "fashion", "makeup", "brunch", "latte", "cappuccino", "espresso", "freddo", "croissant",
            "burger", "sushi", "party", "club", "gym", "fitness", "pilates", "crossfit", "cardio", "workout",
            "weekend", "booking", "airbnb", "uber", "wolt", "efood", "ikea", "lidl", "zara", "fifa", "top",
        };

        public static bool IsCommonGreekShortWord(string word)
        {
            return word.ToLowerInvariant() switch
            {
                "to" or "ta" or "ti" or "se" or "me" or "na" or "den" or "einai" or "gia" or "kai" or "apo" or "tha" or "thn" or "ths" or
                "sto" or "sta" or "sti" or "stin" or "stis" or "stous" or "th" => true,
                _ => false
            };
        }
    }
}
