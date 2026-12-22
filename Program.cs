using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

// Αυτό το πρόγραμμα γράφτηκε από τον Ευστάθιο Τσασάκο στις 12-12-2026 (και ενημερώθηκε στις 22-12-2026 για την έκδοση 1.0.3)

namespace GreekFlow
{
    static class Program
    {
        public const string COPYRIGHT_NOTICE = "GreekFlow v1.0.3 - Copyright © 2026 Efstathios Tsasakos.\nAll Rights Reserved.";
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;

        private static LowLevelKeyboardProc _proc = HookCallback;
        private static IntPtr _hookID = IntPtr.Zero;
        private static Dictionary<string, string> _greekNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static bool _isEnabled = true;
        private static bool _isInjecting = false;
        private static StringBuilder _currentWord = new StringBuilder();
        private static string? _lastConvertedGreek = null;
        private static int _backspacesAfterConversion = 0;

        private static StatusOverlay? _overlay;
        private static TrayManager? _trayManager;

        private static HashSet<string> _englishWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _greekDictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static HashSet<string> _customExceptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _customCharMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _unaccentedGreekDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            LoadEmbeddedDictionaries();
            LoadCustomUserFiles();

            _overlay = new StatusOverlay();
            _trayManager = new TrayManager(_isEnabled, COPYRIGHT_NOTICE);
            _trayManager.OnToggleRequested += ToggleAppState;

            _hookID = SetHook(_proc);

            PlayToggleSound(_isEnabled);
            _overlay.ShowStatus(_isEnabled);
            string gettingStartedText =
            "GreekFlow is now running in your system tray (bottom-right).\n\n" +
            "QUICK START:\n" +
            "1. Set your Windows keyboard to English (US) and type Greeklish as usual.\n" +
            "2. Press Space, Enter, or punctuation to convert words into accented Greek.\n" +
            "3. Common English terms (e.g., email, meeting, Google) are automatically preserved.\n" +
            "4. Capitalize proper names (e.g., Maria, Stathi) for accurate accent placement.\n" +
            "5. Right-Click on Tray Icon to set your own Custom Rules - exceptions and character mappings.\n\n" +
            "CONTROLS:\n" +
            "• Shift + Space : Toggle ON / OFF\n" +
            "• Alt + Shift : Switch to Greek (auto-pauses GreekFlow)\n" +
            "• Tray Icon (Right-click) : Exit\n\n" +
            "No user data is logged or transmitted. Hopefully, it will have been worth the weight.";

            TrayManager.ShowCustomDialog("Getting Started", gettingStartedText);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect(); //Optimization για να ρίξω τη χρήση RAM

            Application.Run();

            UnhookWindowsHookEx(_hookID);
            _trayManager.Dispose();
        }
       
        private static void WriteDiagnosticLog(string message)
        {
            try
            {
                string logPath = Path.Combine(AppContext.BaseDirectory, "greekflow.log");
                File.WriteAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch { /* Αγνοούμε αν ο φάκελος είναι read-only */ }
        }


        private static void LoadEmbeddedDictionaries()
        {
            var assembly = Assembly.GetExecutingAssembly();

            HashSet<string> falseEnglish = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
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
                "alpha", "alfa", "beta", "vita", "gamma", "gama", "delta", "epsilon", "zeta", "zita", "theta", "thita",
                "iota", "giota", "kappa", "kapa", "lambda", "lamda", "sigma", "tau", "taf", "omega",
                "kafe", "kafes", "nero", "psomi", "fagito", "kreas", "psari", "salata", "tyri", "gala",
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

            using (Stream? stream = assembly.GetManifestResourceStream("GreekFlow.en.txt"))
            {
                if (stream != null)
                {
                    using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string word = line.Trim();
                        if ((word.Length > 1 || word.Equals("a", StringComparison.OrdinalIgnoreCase) || word.Equals("i", StringComparison.OrdinalIgnoreCase))
                            && !falseEnglish.Contains(word))
                        {
                            _englishWords.Add(word);
                        }
                        
                    }
                }
            }

                        string[] coreGreekWords = {
                "το", "τα", "τη", "την", "της", "του", "τον", "των", "τους", "τις", "ο", "η", "οι", "λέξη",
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

            foreach (string coreWord in coreGreekWords)
            {
                string phoneticKey = ToPhoneticKey(coreWord);
                if (!_greekDictionary.ContainsKey(phoneticKey))
                    _greekDictionary[phoneticKey] = coreWord;
            }

            using (Stream? stream = assembly.GetManifestResourceStream("GreekFlow.el.txt"))
            {
                
                if (stream != null)
                {
                    using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string word = line.Split('/')[0].Trim();
                        if (word.Length < 2 || !char.IsLetter(word[0])) continue;

                        if (char.IsUpper(word[0])) continue;
                        
                        string phoneticKey = ToPhoneticKey(word);
                        if (!_greekDictionary.ContainsKey(phoneticKey))
                        {
                            _greekDictionary[phoneticKey] = word;
                        }

                        string exactUnaccented = RemoveDiacritics(word).ToLower();
                        if (!_unaccentedGreekDict.ContainsKey(exactUnaccented) && exactUnaccented != word.ToLower())
                        {
                            _unaccentedGreekDict[exactUnaccented] = word;
                        }

                    }
                }
            }


            using (Stream? stream = assembly.GetManifestResourceStream("GreekFlow.names.txt"))
            {
                if (stream != null)
                {
                    using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string name = line.Trim();
                        if (string.IsNullOrEmpty(name)) continue;

                        string phoneticKey = ToPhoneticKey(name);
                        if (!_greekNames.ContainsKey(phoneticKey))
                        {
                            _greekNames[phoneticKey] = name;
                        }
                    }
                }
            }

            if (_greekDictionary.Count == 0 || _englishWords.Count == 0)
            {
                MessageBox.Show(
                    $"ΠΡΟΣΟΧΗ: Δεν φορτώθηκαν τα λεξικά!\nΕλληνικά: {_greekDictionary.Count}\nΑγγλικά: {_englishWords.Count}",
                    "GreekFlow Error"
                );
            }
        }
        public static void LoadCustomUserFiles()
        {
            _customExceptions.Clear();
            _customCharMap.Clear();

            string baseDir = AppContext.BaseDirectory;
            string exceptionsPath = Path.Combine(baseDir, "custom_exceptions.txt");
            string mapPath = Path.Combine(baseDir, "custom_map.txt");

            // 1. Custom Exceptions (Αγγλικά / Όροι που μένουν ανέπαφοι)
            if (!File.Exists(exceptionsPath))
            {
                File.WriteAllText(exceptionsPath, "# Προσθέστε αγγλικές λέξεις (μία ανά γραμμή χωρίς το #) που ΔΕΝ θέλετε να μετατρέπονται. Για εφαρμογή των αλλαγών, πατήστε το Reload Custom Rules:\n# ΠΑΡΑΔΕΙΓΜΑ : schweppes\n", Encoding.UTF8);
            }
            foreach (var line in File.ReadAllLines(exceptionsPath, Encoding.UTF8))
            {
                string trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#")) continue;
                _customExceptions.Add(trimmed);
            }

            // 2. Custom Character Mappings (π.χ. h=η ή v=ω)
            if (!File.Exists(mapPath))
            {
                File.WriteAllText(mapPath, "# Προσθέστε δικές σας αντιστοιχίσεις χαρακτήρων (π.χ. h=η):\n", Encoding.UTF8);
            }
            foreach (var line in File.ReadAllLines(mapPath, Encoding.UTF8))
            {
                string trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#") || !trimmed.Contains('=')) continue;
                var parts = trimmed.Split('=', 2);
                string key = parts[0].Trim().ToLower();
                string val = parts[1].Trim().ToLower();
                if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(val))
                {
                    _customCharMap[key] = val;
                }
            }
        }


        private static void ToggleAppState()
        {
            _isEnabled = !_isEnabled;
            _currentWord.Clear();
            PlayToggleSound(_isEnabled);
            _overlay?.ShowStatus(_isEnabled);
            _trayManager?.UpdateStatus(_isEnabled);
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN && !_isInjecting)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                Keys key = (Keys)vkCode;

                bool shiftPressed = ((GetKeyState((int)Keys.LShiftKey) & 0x8000) != 0) ||
                                    ((GetKeyState((int)Keys.RShiftKey) & 0x8000) != 0);
                bool capsLockOn = Control.IsKeyLocked(Keys.CapsLock);
                bool isUpperCase = shiftPressed ^ capsLockOn;

                if (shiftPressed && key == Keys.Space)
                {
                    ToggleAppState();
                    return (IntPtr)1;
                }

                if (!_isEnabled || !IsTargetKeyboardLayoutActive())
                {
                    _currentWord.Clear();
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }

                bool isSpaceOrEnter = (key == Keys.Space || key == Keys.Enter);
                bool isPunctuation = (key == Keys.OemPeriod || key == Keys.Oemcomma || key == Keys.Oem1 || key == Keys.OemQuestion ||
                                     (shiftPressed && (key == Keys.D1 || key == Keys.Oem1 || key == Keys.OemQuestion)));

                if (isSpaceOrEnter || isPunctuation)
                {
                    if (_currentWord.Length > 0)
                    {
                        string typed = _currentWord.ToString();
                        _currentWord.Clear();

                        // Έλεγχος αν διορθώνουμε την κατάληξη της προηγούμενης λέξης μετά από Backspace
                        if (_lastConvertedGreek != null && _backspacesAfterConversion > 0)
                        {
                            int charsDeletedFromWord = _backspacesAfterConversion - 1;
                            int remainingLength = _lastConvertedGreek.Length - charsDeletedFromWord;

                            if (remainingLength > 0 && remainingLength <= _lastConvertedGreek.Length)
                            {
                                string greekPrefix = _lastConvertedGreek.Substring(0, remainingLength);
                                string combinedWord = greekPrefix + typed;
                                int totalCharsOnScreen = remainingLength + typed.Length;

                                _lastConvertedGreek = null;
                                _backspacesAfterConversion = 0;

                                if (TryProcessAndReplace(combinedWord, key == Keys.Enter, totalCharsOnScreen, isPunctuation))
                                {
                                    if (isSpaceOrEnter)
                                        return (IntPtr)1;
                                }
                                else
                                {
                                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                                }
                            }
                        }

                        _lastConvertedGreek = null;
                        _backspacesAfterConversion = 0;

                        if (TryProcessAndReplace(typed, key == Keys.Enter, typed.Length, isPunctuation))
                        {
                            if (isSpaceOrEnter)
                                return (IntPtr)1;
                        }
                    }
                    else
                    {
                        _lastConvertedGreek = null;
                        _backspacesAfterConversion = 0;
                    }
                }
                else if (key == Keys.Back)
                {
                    if (_currentWord.Length > 0)
                    {
                        _currentWord.Length--;
                    }
                    else if (_lastConvertedGreek != null)
                    {
                        _backspacesAfterConversion++;
                        if (_backspacesAfterConversion > _lastConvertedGreek.Length + 1)
                        {
                            _lastConvertedGreek = null;
                            _backspacesAfterConversion = 0;
                        }
                    }
                }
                else if ((key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9 && !shiftPressed))
                {
                    
                    if (_backspacesAfterConversion == 0)
                    {
                        _lastConvertedGreek = null;
                    }

                    char c = (char)vkCode;
                    _currentWord.Append(isUpperCase ? char.ToUpper(c) : char.ToLower(c));
                }
                else if (key != Keys.LShiftKey && key != Keys.RShiftKey && key != Keys.ShiftKey && key != Keys.Capital)
                {
                    _currentWord.Clear();
                    _lastConvertedGreek = null;
                    _backspacesAfterConversion = 0;
                }

            }

            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }


        private static bool TryProcessAndReplace(string word, bool isEnter, int charsToErase, bool isPunctuation = false)
        {
            if (_customExceptions.Contains(word)) return false;
            bool startsWithUpper = char.IsUpper(word[0]);
            string lower = word.ToLower();
            string lowerWord = word.ToLower(); // Αν ο χρήστης έγραψε με ελληνικό πληκτρολόγιο (π.χ. "καλημερα")
            if (_unaccentedGreekDict.TryGetValue(lowerWord, out string? accentedGreek))
            {
                accentedGreek = ApplyCasing(word, accentedGreek);
                InstantReplace(charsToErase, accentedGreek, isEnter, isPunctuation);
                _lastConvertedGreek = accentedGreek;
                _backspacesAfterConversion = 0;
                return true;
            }

            if (lower is "th" or "thn" or "ths" or "thw" or "oi")
            {
                string exact = lower switch
                {
                    "th" => "τη",
                    "thn" => "την",
                    "ths" => "της",
                    "thw" => "της",
                    "oi" => "οι",
                };
                exact = ApplyCasing(word, exact);
                InstantReplace(charsToErase, exact, isEnter, isPunctuation);
                _lastConvertedGreek = exact;
                _backspacesAfterConversion = 0;
                return true;

            }

            if (startsWithUpper)
            {
                foreach (string greekCandidate in GenerateGreekCandidates(word.ToLower()))
                {
                    string phoneticKey = ToPhoneticKey(greekCandidate);
                    if (_greekNames.TryGetValue(phoneticKey, out string? correctedName))
                    {
                        correctedName = ApplyCasing(word, correctedName);
                        InstantReplace(charsToErase, correctedName, isEnter, isPunctuation);
                        _lastConvertedGreek = correctedName;
                        _backspacesAfterConversion = 0;
                        return true;
                    }
                }
            }

            if (_englishWords.Contains(word) && !IsCommonGreekShortWord(word))
            {
                return false;
            }

           
            bool isQwertyCandidate = true;

            string? phoneticFallback = null;

            foreach (string greekCandidate in GenerateGreekCandidates(word.ToLower()))
            {
                phoneticFallback ??= greekCandidate; // Κρατάει τον 1ο φωνητικό υποψήφιο!

                string phoneticKey = ToPhoneticKey(greekCandidate);
                if (_greekDictionary.TryGetValue(phoneticKey, out string? correctedGreek))
                {
                    correctedGreek = ApplyCasing(word, correctedGreek);
                    _lastConvertedGreek = correctedGreek;
                    InstantReplace(word.Length, correctedGreek, isEnter, isPunctuation);
                    return true;
                }
            }

            if (phoneticFallback != null)
            {
                string fallbackGreek = ApplyCasing(word, phoneticFallback);
                  Debug.WriteLine($"[GREEKFLOW DEBUG] Λέξη: '{word}' -> Αποτέλεσμα: '{fallbackGreek}' (Από fallback)");
                InstantReplace(word.Length, fallbackGreek, isEnter, isPunctuation);
                return true;
            }

            return false;
        }



        private static string ApplyCasing(string originalWord, string greekWord)
        {
            if (IsAllUpper(originalWord) && originalWord.Length > 1)
            {
                return RemoveDiacritics(greekWord).ToUpper(new CultureInfo("el-GR"));
            }
            if (char.IsUpper(originalWord[0]))
            {
                return char.ToUpper(greekWord[0], new CultureInfo("el-GR")) + greekWord.Substring(1);
            }
            return greekWord;
        }

        private static string RemoveDiacritics(string text)
        {
            string normalized = text.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }


        private static bool IsCommonGreekShortWord(string word)
        {
            return word.ToLower() switch
            {
                "to" or "ta" or "ti" or "se" or "me" or "na" or "den" or "einai" or "gia" or "kai" or "apo" or "tha" or "thn" or "ths" or
                "sto" or "sta" or "sti" or "stin" or "stis" or "stous" or "th" => true,
                _ => false
            };
        }


        private static bool IsAllUpper(string s)
        {
            foreach (char c in s)
                if (char.IsLetter(c) && !char.IsUpper(c)) return false;
            return true;
        }

        private static IEnumerable<string> GenerateGreekCandidates(string input)
        {
            List<string> results = new List<string>();
            GenerateRecursive(input, 0, new StringBuilder(), results);
            results.Add(QwertyToGreek(input));
            return results;
        }


        private static string QwertyToGreek(string input)
        {
            StringBuilder sb = new StringBuilder(input.Length);
            foreach (char c in input.ToLower())
            {
                sb.Append(c switch
                {
                    'w' => 'ς',
                    'e' => 'ε',
                    'r' => 'ρ',
                    't' => 'τ',
                    'y' => 'υ',
                    'u' => 'θ',
                    'i' => 'ι',
                    'o' => 'ο',
                    'p' => 'π',
                    'a' => 'α',
                    's' => 'σ',
                    'd' => 'δ',
                    'f' => 'φ',
                    'g' => 'γ',
                    'h' => 'η',
                    'j' => 'ξ',
                    'k' => 'κ',
                    'l' => 'λ',
                    'z' => 'ζ',
                    'x' => 'χ',
                    'c' => 'ψ',
                    'v' => 'ω',
                    'b' => 'β',
                    'n' => 'ν',
                    'm' => 'μ',
                    _ => c
                });
            }
            return sb.ToString();
        }


        private static void GenerateRecursive(string input, int index, StringBuilder current, List<string> results)
        {
            if (results.Count > 32) return;

            if (index >= input.Length)
            {
                string res = current.ToString();
                if (res.Length > 0 && res[res.Length - 1] == 'σ')
                    res = res.Substring(0, res.Length - 1) + 'ς';
                results.Add(res);
                return;
            }

            int lenBefore = current.Length;

            // 1. Custom Mappings του χρήστη (υπερισχύουν όλων των κανόνων)
            foreach (var kvp in _customCharMap)
            {
                if (input.Substring(index).StartsWith(kvp.Key, StringComparison.OrdinalIgnoreCase))
                {
                    current.Append(kvp.Value);
                    GenerateRecursive(input, index + kvp.Key.Length, current, results);
                    current.Length = lenBefore;
                    return;
                }
            }

            // 2. Αν ο χαρακτήρας είναι ήδη Ελληνικός (π.χ. από διόρθωση Backspace "γράφ" + "w")
            char ch = input[index];
            if ((ch >= 'Α' && ch <= 'ώ') || ch == 'ς')
            {
                current.Append(ch);
                GenerateRecursive(input, index + 1, current, results);
                current.Length = lenBefore;
                return;
            }

            // 3. Δίψηφα
            if (index + 1 < input.Length)
            {
                string two = input.Substring(index, 2);
                switch (two)
                {
                    case "th":
                        current.Append('θ');
                        GenerateRecursive(input, index + 2, current, results);
                        current.Length = lenBefore;
                        return;
                    case "ch":
                        current.Append('χ'); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        current.Append("χη"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "ps":
                        current.Append('ψ'); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        current.Append("πσ"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "ks":
                        current.Append('ξ'); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "ou":
                    case "oy":
                        current.Append("ου"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "mp":
                        current.Append("μπ"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "nt":
                        current.Append("ντ"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "ts":
                        current.Append("τσ"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "tz":
                        current.Append("τζ"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                    case "gk":
                        current.Append("γκ"); GenerateRecursive(input, index + 2, current, results); current.Length = lenBefore;
                        return;
                }
            }

            // 4. Μονοί χαρακτήρες
            char c = input[index];
            switch (c)
            {
                case 'u':
                    current.Append('υ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append("ου"); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append('θ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                case 'v':
                    current.Append('β'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append('υ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append('ω'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                case 'w':
                    current.Append('ω'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append('ς'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                case 'x':
                    current.Append('χ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append('ξ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                case 'j':
                    current.Append('ξ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                case 'c':
                    current.Append('ψ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                case 'b':
                    current.Append('β'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append("μπ"); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                case 'd':
                    current.Append('δ'); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    current.Append("ντ"); GenerateRecursive(input, index + 1, current, results); current.Length = lenBefore;
                    break;
                default:
                    char mapped = c switch
                    {
                        'a' => 'α',
                        'g' => 'γ',
                        'e' => 'ε',
                        'z' => 'ζ',
                        'h' => 'η',
                        'i' => 'ι',
                        'k' => 'κ',
                        'l' => 'λ',
                        'm' => 'μ',
                        'n' => 'ν',
                        'o' => 'ο',
                        'p' => 'π',
                        'r' => 'ρ',
                        's' => 'σ',
                        't' => 'τ',
                        'f' => 'φ',
                        'y' => 'υ',
                        '8' => 'θ',
                        '9' => 'θ',
                        '3' => 'ξ',
                        '4' => 'ψ',
                        _ => c
                    };
                    current.Append(mapped);
                    GenerateRecursive(input, index + 1, current, results);
                    current.Length = lenBefore;
                    break;
            }
        }

        private static string ToPhoneticKey(string greekWord)
        {
            string normalized = greekWord.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder();
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(char.ToLower(c));
                }
            }
            string s = sb.ToString().Normalize(NormalizationForm.FormC);
            s = s.Replace("ει", "ι").Replace("οι", "ι").Replace("υι", "ι")
            .Replace("αι", "ε")
            .Replace("αυ", "αφ").Replace("ευ", "εφ")
            .Replace("γγ", "γκ")
            .Replace("ς", "σ");
            StringBuilder phonetic = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                phonetic.Append(c switch
                {
                    'η' or 'υ' => 'ι',
                    'ω' => 'ο',
                    _ => c
                });
            }
            return phonetic.ToString();
        }
        private static void InstantReplace(int charsToErase, string replacement, bool appendEnter, bool isPunctuation = false)
        {
            _isInjecting = true;
            List<INPUT> inputs = new List<INPUT>();

            try
            {
                for (int i = 0; i < charsToErase; i++)
                {
                    inputs.Add(CreateKeyInput(0x08, false));
                    inputs.Add(CreateKeyInput(0x08, true));
                }

                foreach (char c in replacement)
                {
                    inputs.Add(CreateUnicodeInput(c, false));
                    inputs.Add(CreateUnicodeInput(c, true));
                }

                if (appendEnter)
                {
                    inputs.Add(CreateKeyInput(0x0D, false));
                    inputs.Add(CreateKeyInput(0x0D, true));
                }
                else if (!isPunctuation)
                {
                    inputs.Add(CreateKeyInput(0x20, false));
                    inputs.Add(CreateKeyInput(0x20, true));
                }

                SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            }
            finally
            {
                _isInjecting = false;
            }
        }

        private static INPUT CreateKeyInput(ushort vk, bool keyUp)
        {
            return new INPUT
            {
                type = 1,
                u = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = 0,
                        dwFlags = keyUp ? 0x0002u : 0x0000u,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }
        private static INPUT CreateUnicodeInput(char c, bool keyUp)
        {
            return new INPUT
            {
                type = 1,
                u = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = c,
                        dwFlags = 0x0004u | (keyUp ? 0x0002u : 0x0000u),
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }
        private static void PlayToggleSound(bool turnedOn)
        {
            Task.Run(() =>
            {
                try
                {
                    int sampleRate = 44100;
                    int firstMs = 100;
                    int secondMs = 120;
                    int samples1 = sampleRate * firstMs / 1000;
                    int samples2 = sampleRate * secondMs / 1000;
                    int totalSamples = samples1 + samples2;

                    using MemoryStream ms = new MemoryStream();
                    using BinaryWriter writer = new BinaryWriter(ms);

                    writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                    writer.Write(36 + totalSamples * 2);
                    writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                    writer.Write(Encoding.ASCII.GetBytes("fmt "));
                    writer.Write(16);
                    writer.Write((short)1); // PCM
                    writer.Write((short)1); // Mono
                    writer.Write(sampleRate);
                    writer.Write(sampleRate * 2);
                    writer.Write((short)2);
                    writer.Write((short)16);
                    writer.Write(Encoding.ASCII.GetBytes("data"));
                    writer.Write(totalSamples * 2);

                    double freq1 = turnedOn ? 600.0 : 900.0;
                    double freq2 = turnedOn ? 900.0 : 500.0;

                    for (int i = 0; i < totalSamples; i++)
                    {
                        double t = (double)i / sampleRate;
                        bool isFirst = i < samples1;
                        double freq = isFirst ? freq1 : freq2;
                        int localIndex = isFirst ? i : (i - samples1);
                        int localTotal = isFirst ? samples1 : samples2;

                        double envelope = 1.0 - ((double)localIndex / localTotal);
                        short sample = (short)(Math.Sin(2 * Math.PI * freq * t) * 14000 * envelope);
                        writer.Write(sample);
                    }

                    ms.Position = 0;
                    using System.Media.SoundPlayer player = new System.Media.SoundPlayer(ms);
                    player.PlaySync();
                }
                catch { /* Αγνοούμε αν δεν υπάρχει συσκευή ήχου */ }
            });
        }

        #region Win32 API Imports & Structs
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(Keys vKey);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public InputUnion u; }
        [StructLayout(LayoutKind.Explicit)]
        struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)]
        struct HARDWAREINPUT { public uint uMsg; public ushort wParamL; public ushort wParamH; }
        private static IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule? curModule = curProcess.MainModule)
            {
                return SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(curModule?.ModuleName ?? ""), 0);
            }
        }
        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        private static bool IsTargetKeyboardLayoutActive()
        {
            IntPtr foregroundWindow = GetForegroundWindow();
            uint threadId = GetWindowThreadProcessId(foregroundWindow, out _);
            IntPtr hkl = GetKeyboardLayout(threadId);
            int langId = (int)hkl & 0xFFFF;

            return langId == 0x0409 || langId == 0x0408;
        }

        #endregion
    }
}