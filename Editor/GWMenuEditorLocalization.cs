using System.Collections.Generic;
using UnityEditor;

namespace Gireisonworks.MenuEditor
{
    public enum GWLanguage { English, Deutsch, Francais, Espanol, Italiano }

    /// <summary>Simple editor localization. Order of each array: EN, DE, FR, ES, IT.</summary>
    public static class GWLoc
    {
        const string PrefKey = "Gireisonworks.MenuEditor.Language";
        const string LegacyPrefKey = "Gireisonworks.MenuAdjuster.Language"; // name before the rename to Menu Editor

        public static readonly string[] LanguageNames = { "English", "Deutsch", "Français", "Español", "Italiano" };

        public static GWLanguage Language
        {
            get => (GWLanguage)EditorPrefs.GetInt(PrefKey, EditorPrefs.GetInt(LegacyPrefKey, (int)GWLanguage.English));
            set => EditorPrefs.SetInt(PrefKey, (int)value);
        }

        public static string T(string key)
        {
            if (!Strings.TryGetValue(key, out var arr)) return key;
            int i = (int)Language;
            return i < arr.Length && !string.IsNullOrEmpty(arr[i]) ? arr[i] : arr[0];
        }

        public static string T(string key, params object[] args) => string.Format(T(key), args);

        static readonly Dictionary<string, string[]> Strings = new Dictionary<string, string[]>
        {
            // ---------------------------------------------------------------- general
            { "title", new[] { "Gireisonworks – Menu Editor", "Gireisonworks – Menu Editor", "Gireisonworks – Menu Editor", "Gireisonworks – Menu Editor", "Gireisonworks – Menu Editor" } },
            { "language", new[] { "Language", "Sprache", "Langue", "Idioma", "Lingua" } },
            { "noSdk", new[] {
                "VRChat Avatars SDK 3 not found. Please import the VRChat SDK (VRChat Creator Companion) into this project.",
                "VRChat Avatars SDK 3 nicht gefunden. Bitte das VRChat SDK (VRChat Creator Companion) in dieses Projekt importieren.",
                "VRChat Avatars SDK 3 introuvable. Importez le SDK VRChat (VRChat Creator Companion) dans ce projet.",
                "No se encontró VRChat Avatars SDK 3. Importa el SDK de VRChat (VRChat Creator Companion) en este proyecto.",
                "VRChat Avatars SDK 3 non trovato. Importa l'SDK di VRChat (VRChat Creator Companion) in questo progetto." } },
            { "avatar", new[] { "Avatar", "Avatar", "Avatar", "Avatar", "Avatar" } },
            { "avatarTip", new[] {
                "Avatar with a VRC Avatar Descriptor in the scene. Menu, parameters and animators are read from it.",
                "Avatar mit VRC Avatar Descriptor in der Szene. Menü, Parameter und Animatoren werden daraus gelesen.",
                "Avatar avec un VRC Avatar Descriptor dans la scène. Le menu, les paramètres et les animators en sont lus.",
                "Avatar con VRC Avatar Descriptor en la escena. Se leen de él el menú, los parámetros y los animators.",
                "Avatar con VRC Avatar Descriptor nella scena. Menu, parametri e animator vengono letti da esso." } },
            { "menu", new[] { "Menu", "Menü", "Menu", "Menú", "Menu" } },
            { "parameters", new[] { "Parameters", "Parameter", "Paramètres", "Parámetros", "Parametri" } },
            { "noDescriptor", new[] {
                "This object has no VRC Avatar Descriptor.",
                "Dieses Objekt hat keinen VRC Avatar Descriptor.",
                "Cet objet n'a pas de VRC Avatar Descriptor.",
                "Este objeto no tiene VRC Avatar Descriptor.",
                "Questo oggetto non ha un VRC Avatar Descriptor." } },
            { "noAvatarHint", new[] {
                "No avatar assigned: animators are not checked.",
                "Kein Avatar zugewiesen: Animatoren werden nicht geprüft.",
                "Aucun avatar assigné : les animators ne sont pas vérifiés.",
                "Sin avatar asignado: no se revisan los animators.",
                "Nessun avatar assegnato: gli animator non vengono controllati." } },
            { "scanInfo", new[] {
                "{0} animator(s) analysed (hover for the list)",
                "{0} Animator(en) analysiert (Maus drüber für die Liste)",
                "{0} animator(s) analysé(s) (survolez pour la liste)",
                "{0} animator(s) analizado(s) (pasa el ratón para ver la lista)",
                "{0} animator analizzati (passa il mouse per l'elenco)" } },
            { "rescan", new[] { "Analyse avatar again", "Avatar neu analysieren", "Réanalyser l'avatar", "Volver a analizar", "Rianalizza avatar" } },
            { "rescanTip", new[] {
                "Reads all animators and components again, e.g. after you changed the FX layer.",
                "Liest alle Animatoren und Komponenten neu ein, z. B. nachdem du den FX-Layer geändert hast.",
                "Relit tous les animators et composants, p. ex. après une modification du layer FX.",
                "Vuelve a leer todos los animators y componentes, p. ej. tras cambiar la capa FX.",
                "Rilegge tutti gli animator e i componenti, ad es. dopo aver modificato il layer FX." } },
            { "bitsShort", new[] { "Sync: {0} / {1} bits", "Sync: {0} / {1} Bit", "Sync : {0} / {1} bits", "Sync: {0} / {1} bits", "Sync: {0} / {1} bit" } },
            { "bitUnit", new[] { "bits", "Bit", "bits", "bits", "bit" } },
            { "buildToolsInfo", new[] {
                "This avatar uses {0}. Menu entries that these tools only add during the build are not shown here. Their animators are included in the analysis.",
                "Dieser Avatar nutzt {0}. Menüpunkte, die diese Tools erst beim Build hinzufügen, werden hier nicht angezeigt. Ihre Animatoren sind in der Analyse enthalten.",
                "Cet avatar utilise {0}. Les entrées de menu que ces outils n'ajoutent qu'au build ne sont pas affichées ici. Leurs animators sont inclus dans l'analyse.",
                "Este avatar usa {0}. Las entradas que estas herramientas añaden solo al compilar no se muestran aquí. Sus animators sí se incluyen en el análisis.",
                "Questo avatar usa {0}. Le voci di menu che questi strumenti aggiungono solo durante la build non sono mostrate qui. I loro animator sono inclusi nell'analisi." } },
            { "tabMenu", new[] { "Menu", "Menü", "Menu", "Menú", "Menu" } },
            { "tabParams", new[] { "Parameters & sync", "Parameter & Sync", "Paramètres & sync", "Parámetros y sync", "Parametri & sync" } },
            { "tabBackups", new[] { "Backups", "Backups", "Sauvegardes", "Copias de seguridad", "Backup" } },
            { "noMenu", new[] {
                "Assign an avatar (or an expressions menu) to get started.",
                "Weise einen Avatar (oder ein Expressions-Menü) zu, um loszulegen.",
                "Assignez un avatar (ou un menu d'expressions) pour commencer.",
                "Asigna un avatar (o un menú de expresiones) para empezar.",
                "Assegna un avatar (o un menu delle espressioni) per iniziare." } },
            { "cancel", new[] { "Cancel", "Abbrechen", "Annuler", "Cancelar", "Annulla" } },
            { "unnamed", new[] { "(no name)", "(ohne Namen)", "(sans nom)", "(sin nombre)", "(senza nome)" } },
            { "root", new[] { "Expressions", "Expressions", "Expressions", "Expressions", "Expressions" } },
            { "rootCenter", new[] { "Expressions", "Expressions", "Expressions", "Expressions", "Expressions" } },
            { "back", new[] { "Back", "Zurück", "Retour", "Atrás", "Indietro" } },

            // ---------------------------------------------------------------- tree / radial
            { "structure", new[] { "Structure", "Struktur", "Structure", "Estructura", "Struttura" } },
            { "onlyProblems", new[] { "Only show problems", "Nur Probleme anzeigen", "Afficher seulement les problèmes", "Solo mostrar problemas", "Mostra solo i problemi" } },
            { "onlyProblemsTip", new[] {
                "Shows only entries with a warning or error (and the sub-menus that contain them).",
                "Zeigt nur Einträge mit Warnung oder Fehler (und die Untermenüs, die sie enthalten).",
                "N'affiche que les entrées avec un avertissement ou une erreur (et les sous-menus qui les contiennent).",
                "Muestra solo entradas con advertencia o error (y los submenús que las contienen).",
                "Mostra solo le voci con avviso o errore (e i sottomenu che le contengono)." } },
            { "expandAll", new[] { "Expand all", "Alle aufklappen", "Tout déplier", "Expandir todo", "Espandi tutto" } },
            { "collapseAll", new[] { "Collapse all", "Alle zuklappen", "Tout replier", "Contraer todo", "Comprimi tutto" } },
            { "count", new[] { "{0} / {1} entries", "{0} / {1} Einträge", "{0} / {1} entrées", "{0} / {1} entradas", "{0} / {1} voci" } },
            { "emptyMenu", new[] { "Empty menu", "Leeres Menü", "Menu vide", "Menú vacío", "Menu vuoto" } },
            { "dropToParent", new[] { "Drop here: move up one level", "Hier ablegen: eine Ebene höher", "Déposer ici : remonter d'un niveau", "Soltar aquí: subir un nivel", "Rilascia qui: sali di un livello" } },
            { "add", new[] { "+ New entry", "+ Neuer Eintrag", "+ Nouvelle entrée", "+ Nueva entrada", "+ Nuova voce" } },
            { "paste", new[] { "Paste", "Einfügen", "Coller", "Pegar", "Incolla" } },
            { "radialHint", new[] {
                "Click: select · Double-click: open · Drag: reorder (centre = up) · Right-click: actions",
                "Klick: auswählen · Doppelklick: öffnen · Ziehen: sortieren (Mitte = eine Ebene hoch) · Rechtsklick: Aktionen",
                "Clic : sélectionner · Double-clic : ouvrir · Glisser : réordonner (centre = remonter) · Clic droit : actions",
                "Clic: seleccionar · Doble clic: abrir · Arrastrar: reordenar (centro = subir) · Clic derecho: acciones",
                "Clic: seleziona · Doppio clic: apri · Trascina: riordina (centro = su) · Clic destro: azioni" } },
            { "tToggle", new[] { "Toggle", "Toggle", "Toggle", "Toggle", "Toggle" } },
            { "tButton", new[] { "Button", "Button", "Bouton", "Botón", "Pulsante" } },
            { "tSubMenu", new[] { "Sub-menu", "Untermenü", "Sous-menu", "Submenú", "Sottomenu" } },
            { "tRadial", new[] { "Radial puppet", "Radial Puppet", "Radial Puppet", "Radial Puppet", "Radial Puppet" } },
            { "tTwoAxis", new[] { "Two-axis puppet", "Two-Axis Puppet", "Two-Axis Puppet", "Two-Axis Puppet", "Two-Axis Puppet" } },
            { "tFourAxis", new[] { "Four-axis puppet", "Four-Axis Puppet", "Four-Axis Puppet", "Four-Axis Puppet", "Four-Axis Puppet" } },

            // ---------------------------------------------------------------- inspector
            { "entry", new[] { "Entry", "Eintrag", "Entrée", "Entrada", "Voce" } },
            { "name", new[] { "Name", "Name", "Nom", "Nombre", "Nome" } },
            { "icon", new[] { "Icon", "Icon", "Icône", "Icono", "Icona" } },
            { "type", new[] { "Type", "Typ", "Type", "Tipo", "Tipo" } },
            { "parameter", new[] { "Parameter", "Parameter", "Paramètre", "Parámetro", "Parametro" } },
            { "paramOptional", new[] { "Parameter (opt.)", "Parameter (opt.)", "Paramètre (opt.)", "Parámetro (opc.)", "Parametro (opz.)" } },
            { "paramOptionalTip", new[] {
                "Optional: set to the value while this menu / puppet is open.",
                "Optional: wird auf den Wert gesetzt, solange dieses Menü / Puppet offen ist.",
                "Optionnel : prend la valeur tant que ce menu / puppet est ouvert.",
                "Opcional: toma el valor mientras este menú / puppet está abierto.",
                "Opzionale: assume il valore finché questo menu / puppet è aperto." } },
            { "value", new[] { "Value", "Wert", "Valeur", "Valor", "Valore" } },
            { "valueBoolTip", new[] {
                "Value the bool parameter gets when the entry is active (usually on).",
                "Wert, den der Bool-Parameter bekommt, wenn der Eintrag aktiv ist (meist an).",
                "Valeur du paramètre bool quand l'entrée est active (généralement activé).",
                "Valor del parámetro bool cuando la entrada está activa (normalmente activado).",
                "Valore del parametro bool quando la voce è attiva (di solito attivo)." } },
            { "subMenu", new[] { "Sub-menu", "Untermenü", "Sous-menu", "Submenú", "Sottomenu" } },
            { "open", new[] { "Open", "Öffnen", "Ouvrir", "Abrir", "Apri" } },
            { "createSub", new[] { "Create new", "Neu erstellen", "Créer", "Crear nuevo", "Crea nuovo" } },
            { "subCreated", new[] { "Created {0}", "{0} erstellt", "{0} créé", "{0} creado", "{0} creato" } },
            { "slotsMissing", new[] {
                "Sub-parameter slots are missing. Change the type once to fix them.",
                "Es fehlen Sub-Parameter-Felder. Typ einmal umstellen, um sie anzulegen.",
                "Des emplacements de sous-paramètres manquent. Changez le type une fois pour les créer.",
                "Faltan huecos de subparámetros. Cambia el tipo una vez para crearlos.",
                "Mancano slot dei sottoparametri. Cambia il tipo una volta per crearli." } },
            { "labels", new[] { "Labels", "Beschriftungen", "Libellés", "Etiquetas", "Etichette" } },
            { "axisH", new[] { "Horizontal", "Horizontal", "Horizontal", "Horizontal", "Orizzontale" } },
            { "axisV", new[] { "Vertical", "Vertikal", "Vertical", "Vertical", "Verticale" } },
            { "axisRot", new[] { "Rotation", "Rotation", "Rotation", "Rotación", "Rotazione" } },
            { "dirUp", new[] { "Up", "Oben", "Haut", "Arriba", "Su" } },
            { "dirRight", new[] { "Right", "Rechts", "Droite", "Derecha", "Destra" } },
            { "dirDown", new[] { "Down", "Unten", "Bas", "Abajo", "Giù" } },
            { "dirLeft", new[] { "Left", "Links", "Gauche", "Izquierda", "Sinistra" } },
            { "pickParam", new[] { "Pick from the parameter list", "Aus der Parameterliste wählen", "Choisir dans la liste des paramètres", "Elegir de la lista de parámetros", "Scegli dall'elenco dei parametri" } },
            { "noParamsInList", new[] { "(parameter list is empty)", "(Parameterliste ist leer)", "(liste des paramètres vide)", "(lista de parámetros vacía)", "(elenco parametri vuoto)" } },
            { "builtIn", new[] { "VRChat built-in parameter", "VRChat-eigener Parameter", "Paramètre intégré de VRChat", "Parámetro integrado de VRChat", "Parametro integrato di VRChat" } },
            { "notInList", new[] { "Not in the parameter list!", "Nicht in der Parameterliste!", "Absent de la liste des paramètres !", "¡No está en la lista de parámetros!", "Non è nell'elenco dei parametri!" } },
            { "addParam", new[] { "Add", "Hinzufügen", "Ajouter", "Añadir", "Aggiungi" } },
            { "synced", new[] { "synced", "synchronisiert", "synchronisé", "sincronizado", "sincronizzato" } },
            { "local", new[] { "local", "lokal", "local", "local", "locale" } },
            { "saved", new[] { "saved", "gespeichert", "sauvegardé", "guardado", "salvato" } },
            { "notSaved", new[] { "not saved", "nicht gespeichert", "non sauvegardé", "no guardado", "non salvato" } },
            { "diagnosis", new[] { "Check", "Prüfung", "Vérification", "Comprobación", "Verifica" } },
            { "noIssues", new[] { "No problems found.", "Keine Probleme gefunden.", "Aucun problème trouvé.", "No se encontraron problemas.", "Nessun problema trovato." } },
            { "useMenu", new[] { "Used by {0} menu entr(y/ies)", "Von {0} Menüpunkt(en) verwendet", "Utilisé par {0} entrée(s) de menu", "Usado por {0} entrada(s) de menú", "Usato da {0} voce/i di menu" } },
            { "useAnim", new[] { "Animator: {0}", "Animator: {0}", "Animator : {0}", "Animator: {0}", "Animator: {0}" } },
            { "useAnimNone", new[] { "Not used in any animator", "In keinem Animator verwendet", "Utilisé dans aucun animator", "No se usa en ningún animator", "Non usato in nessun animator" } },
            { "useDriver", new[] { "Set by {0} parameter driver(s)", "Von {0} Parameter Driver(n) gesetzt", "Défini par {0} parameter driver(s)", "Establecido por {0} parameter driver(s)", "Impostato da {0} parameter driver" } },
            { "useComp", new[] { "Component: {0}", "Komponente: {0}", "Composant : {0}", "Componente: {0}", "Componente: {0}" } },
            { "duplicate", new[] { "Duplicate", "Duplizieren", "Dupliquer", "Duplicar", "Duplica" } },
            { "moveTo", new[] { "Move to…", "Verschieben…", "Déplacer…", "Mover a…", "Sposta in…" } },
            { "delete", new[] { "Remove", "Entfernen", "Supprimer", "Eliminar", "Rimuovi" } },
            { "menuFile", new[] { "Menu file", "Menü-Datei", "Fichier menu", "Archivo de menú", "File menu" } },
            { "selectHint", new[] {
                "Select an entry in the radial menu or in the structure on the left to edit it.",
                "Wähle einen Eintrag im Radialmenü oder links in der Struktur aus, um ihn zu bearbeiten.",
                "Sélectionnez une entrée dans le menu radial ou dans la structure à gauche pour la modifier.",
                "Selecciona una entrada en el menú radial o en la estructura de la izquierda para editarla.",
                "Seleziona una voce nel menu radiale o nella struttura a sinistra per modificarla." } },
            { "menuSummary", new[] {
                "{0} / {1} entries, {2} with problems.",
                "{0} / {1} Einträge, {2} davon mit Problemen.",
                "{0} / {1} entrées, dont {2} avec des problèmes.",
                "{0} / {1} entradas, {2} con problemas.",
                "{0} / {1} voci, {2} con problemi." } },

            // ---------------------------------------------------------------- issues
            { "issNoSub", new[] {
                "Sub-menu without a menu assigned. Opening it does nothing.",
                "Untermenü ohne zugewiesenes Menü. Öffnen bewirkt nichts.",
                "Sous-menu sans menu assigné. L'ouvrir ne fait rien.",
                "Submenú sin menú asignado. Abrirlo no hace nada.",
                "Sottomenu senza menu assegnato. Aprirlo non fa nulla." } },
            { "issEmptySub", new[] { "The sub-menu is empty.", "Das Untermenü ist leer.", "Le sous-menu est vide.", "El submenú está vacío.", "Il sottomenu è vuoto." } },
            { "issTooMany", new[] {
                "{0} entries: VRChat shows at most 8 per menu.",
                "{0} Einträge: VRChat zeigt höchstens 8 pro Menü.",
                "{0} entrées : VRChat en affiche au plus 8 par menu.",
                "{0} entradas: VRChat muestra como máximo 8 por menú.",
                "{0} voci: VRChat ne mostra al massimo 8 per menu." } },
            { "issNoParam", new[] {
                "No parameter: this entry does nothing.",
                "Kein Parameter: dieser Eintrag bewirkt nichts.",
                "Aucun paramètre : cette entrée ne fait rien.",
                "Sin parámetro: esta entrada no hace nada.",
                "Nessun parametro: questa voce non fa nulla." } },
            { "issNoSubParams", new[] {
                "No puppet parameters assigned: this entry does nothing.",
                "Keine Puppet-Parameter zugewiesen: dieser Eintrag bewirkt nichts.",
                "Aucun paramètre de puppet assigné : cette entrée ne fait rien.",
                "Sin parámetros de puppet: esta entrada no hace nada.",
                "Nessun parametro puppet assegnato: questa voce non fa nulla." } },
            { "issUnknownType", new[] { "Unknown control type {0}.", "Unbekannter Eintragstyp {0}.", "Type d'entrée inconnu {0}.", "Tipo de entrada desconocido {0}.", "Tipo di voce sconosciuto {0}." } },
            { "issParamMissing", new[] {
                "Parameter \"{0}\" is not in the parameter list, so this entry does nothing in VRChat.",
                "Parameter \"{0}\" fehlt in der Parameterliste, daher bewirkt der Eintrag in VRChat nichts.",
                "Le paramètre « {0} » n'est pas dans la liste des paramètres : l'entrée ne fait rien dans VRChat.",
                "El parámetro \"{0}\" no está en la lista de parámetros, así que la entrada no hace nada en VRChat.",
                "Il parametro \"{0}\" non è nell'elenco dei parametri, quindi la voce non fa nulla in VRChat." } },
            { "issNeedFloat", new[] {
                "Puppets need a Float parameter, \"{0}\" is not a Float.",
                "Puppets brauchen einen Float-Parameter, \"{0}\" ist kein Float.",
                "Les puppets nécessitent un paramètre Float, « {0} » n'en est pas un.",
                "Los puppets necesitan un parámetro Float, \"{0}\" no lo es.",
                "I puppet richiedono un parametro Float, \"{0}\" non lo è." } },
            { "issParamUnused", new[] {
                "\"{0}\" is not used in any animator or component. The entry most likely does nothing.",
                "\"{0}\" wird in keinem Animator und keiner Komponente verwendet. Der Eintrag bewirkt sehr wahrscheinlich nichts.",
                "« {0} » n'est utilisé dans aucun animator ni composant. L'entrée ne fait très probablement rien.",
                "\"{0}\" no se usa en ningún animator ni componente. Lo más probable es que la entrada no haga nada.",
                "\"{0}\" non è usato in nessun animator o componente. Molto probabilmente la voce non fa nulla." } },
            { "issDeadAnim", new[] {
                "The animations behind \"{0}\" only point to objects that no longer exist on the avatar (removed?).",
                "Die Animationen hinter \"{0}\" zeigen nur auf Objekte, die es am Avatar nicht mehr gibt (entfernt?).",
                "Les animations derrière « {0} » ne visent que des objets qui n'existent plus sur l'avatar (supprimés ?).",
                "Las animaciones de \"{0}\" solo apuntan a objetos que ya no existen en el avatar (¿eliminados?).",
                "Le animazioni di \"{0}\" puntano solo a oggetti che non esistono più sull'avatar (rimossi?)." } },

            // ---------------------------------------------------------------- unsync banner / notes
            { "pendTitle", new[] {
                "Parameters no longer used by any menu entry",
                "Parameter ohne Menüpunkt",
                "Paramètres utilisés par aucune entrée de menu",
                "Parámetros que ya no usa ninguna entrada de menú",
                "Parametri non più usati da alcuna voce di menu" } },
            { "pendText", new[] {
                "No other menu entry uses these parameters any more. Stop syncing them to free sync bits. The default value is now the value the parameter always has, e.g. on, if an outfit should stay visible. Saved no longer matters once nothing can change the parameter.",
                "Diese Parameter verwendet kein anderer Menüpunkt mehr. Schalte die Synchronisierung ab, um Sync-Bits freizugeben. Der Default-Wert ist ab jetzt der Wert, den der Parameter immer hat, z. B. an, wenn ein Outfit sichtbar bleiben soll. Saved spielt keine Rolle mehr, sobald nichts den Parameter ändern kann.",
                "Plus aucune entrée de menu n'utilise ces paramètres. Désactivez leur synchronisation pour libérer des bits. La valeur par défaut est désormais la valeur permanente du paramètre, p. ex. activé si une tenue doit rester visible. Saved n'a plus d'importance si plus rien ne peut modifier le paramètre.",
                "Ninguna otra entrada de menú usa ya estos parámetros. Desactiva su sincronización para liberar bits. El valor por defecto pasa a ser el valor permanente del parámetro, p. ej. activado si un atuendo debe seguir visible. Saved ya no importa si nada puede cambiar el parámetro.",
                "Nessun'altra voce di menu usa più questi parametri. Disattiva la sincronizzazione per liberare bit. Il valore predefinito diventa il valore permanente del parametro, ad es. attivo se un outfit deve restare visibile. Saved non conta più se niente può modificare il parametro." } },
            { "pendApply", new[] { "Apply changes (frees {0} bits)", "Änderungen übernehmen ({0} Bit frei)", "Appliquer (libère {0} bits)", "Aplicar cambios (libera {0} bits)", "Applica modifiche (libera {0} bit)" } },
            { "pendApplyNoBits", new[] { "Apply changes", "Änderungen übernehmen", "Appliquer", "Aplicar cambios", "Applica modifiche" } },
            { "pendUnsync", new[] { "Stop syncing (synced = false)", "Sync abschalten (synced = false)", "Désynchroniser (synced = false)", "Quitar sync (synced = false)", "Disattiva sync (synced = false)" } },
            { "pendUnsyncTip", new[] {
                "The parameter keeps working locally, but no longer uses sync bits. Other players see the default value.",
                "Der Parameter funktioniert lokal weiter, belegt aber keine Sync-Bits mehr. Andere Spieler sehen den Default-Wert.",
                "Le paramètre fonctionne toujours localement, mais n'utilise plus de bits de sync. Les autres joueurs voient la valeur par défaut.",
                "El parámetro sigue funcionando localmente, pero ya no usa bits de sync. Los demás ven el valor por defecto.",
                "Il parametro funziona ancora in locale, ma non usa più bit di sync. Gli altri giocatori vedono il valore predefinito." } },
            { "pendAlreadyLocal", new[] { "already local (not synced)", "bereits lokal (nicht synchronisiert)", "déjà local (non synchronisé)", "ya es local (no sincronizado)", "già locale (non sincronizzato)" } },
            { "pendSaved", new[] { "Saved", "Saved (gespeichert)", "Saved (sauvegardé)", "Saved (guardado)", "Saved (salvato)" } },
            { "pendSavedTip", new[] {
                "Saved keeps the last value across avatar changes and rejoins. Without a menu entry, the value can no longer change, so this can usually be turned off.",
                "Saved behält den letzten Wert über Avatarwechsel und Rejoins hinweg. Ohne Menüpunkt kann sich der Wert nicht mehr ändern, daher kann das meist aus.",
                "Saved conserve la dernière valeur entre changements d'avatar et reconnexions. Sans entrée de menu, la valeur ne peut plus changer : on peut généralement le désactiver.",
                "Saved conserva el último valor entre cambios de avatar y reconexiones. Sin entrada de menú, el valor ya no puede cambiar, así que normalmente se puede desactivar.",
                "Saved mantiene l'ultimo valore tra cambi di avatar e rientri. Senza voce di menu il valore non può più cambiare, quindi di solito si può disattivare." } },
            { "pendDefault", new[] { "Default value", "Default-Wert", "Valeur par défaut", "Valor por defecto", "Valore predefinito" } },
            { "pendDefaultTip", new[] {
                "From now on the parameter always has this value (unless something else changes it). Choose the state the avatar should keep.",
                "Diesen Wert hat der Parameter ab jetzt immer (sofern ihn nichts anderes ändert). Wähle den Zustand, den der Avatar behalten soll.",
                "Le paramètre aura désormais toujours cette valeur (sauf si autre chose la modifie). Choisissez l'état que l'avatar doit garder.",
                "A partir de ahora el parámetro siempre tendrá este valor (salvo que otra cosa lo cambie). Elige el estado que debe mantener el avatar.",
                "D'ora in poi il parametro avrà sempre questo valore (a meno che altro lo modifichi). Scegli lo stato che l'avatar deve mantenere." } },
            { "pendUseMenuValue", new[] { "Use menu entry value ({0})", "Wert des Menüpunkts ({0})", "Valeur de l'entrée ({0})", "Valor de la entrada ({0})", "Valore della voce ({0})" } },
            { "pendUseMenuValueTip", new[] {
                "Sets the default to the value the removed entry set when it was on. The state that entry switched on stays permanently.",
                "Setzt den Default auf den Wert, den der entfernte Menüpunkt im eingeschalteten Zustand gesetzt hat. Der Zustand, den der Menüpunkt eingeschaltet hat, bleibt dann dauerhaft.",
                "Met la valeur par défaut à celle que l'entrée supprimée appliquait lorsqu'elle était activée. L'état qu'elle activait reste alors permanent.",
                "Pone el valor por defecto en el que aplicaba la entrada eliminada al estar activada. El estado que activaba queda así permanente.",
                "Imposta il predefinito al valore che la voce rimossa applicava quando era attiva. Lo stato che attivava resta così permanente." } },
            { "pendDone", new[] {
                "{0} parameter(s) adjusted ({1} bits freed)",
                "{0} Parameter angepasst ({1} Bit frei)",
                "{0} paramètre(s) ajusté(s) ({1} bits libérés)",
                "{0} parámetro(s) ajustado(s) ({1} bits liberados)",
                "{0} parametro/i modificati ({1} bit liberati)" } },
            { "pendDoneNoBits", new[] { "{0} parameter(s) adjusted", "{0} Parameter angepasst", "{0} paramètre(s) ajusté(s)", "{0} parámetro(s) ajustado(s)", "{0} parametro/i modificati" } },
            { "undoParamCleanup", new[] { "Adjust parameters", "Parameter anpassen", "Ajuster les paramètres", "Ajustar parámetros", "Modifica parametri" } },
            { "on", new[] { "on", "an", "activé", "activado", "attivo" } },
            { "off", new[] { "off", "aus", "désactivé", "desactivado", "disattivo" } },
            { "paramFile", new[] { "Parameter file", "Parameterdatei", "Fichier de paramètres", "Archivo de parámetros", "File dei parametri" } },
            { "paramFileTip", new[] {
                "How the parameters of this entry are set up in the expression parameters. Changes are saved immediately and can be undone with Ctrl+Z.",
                "So sind die Parameter dieses Eintrags in den Expression-Parametern eingestellt. Änderungen werden sofort gespeichert und lassen sich mit Strg+Z rückgängig machen.",
                "Réglages des paramètres de cette entrée dans les paramètres d'expression. Les modifications sont enregistrées immédiatement et annulables avec Ctrl+Z.",
                "Así están configurados los parámetros de esta entrada en los parámetros de expresión. Los cambios se guardan al instante y se pueden deshacer con Ctrl+Z.",
                "Impostazioni dei parametri di questa voce nei parametri delle espressioni. Le modifiche vengono salvate subito e si annullano con Ctrl+Z." } },
            { "paramDefaultTip", new[] {
                "Value the parameter has when the avatar is loaded, e.g. whether a toggle starts on or off.",
                "Wert, den der Parameter beim Laden des Avatars hat, z. B. ob ein Toggle an oder aus startet.",
                "Valeur du paramètre au chargement de l'avatar, p. ex. si un toggle démarre activé ou désactivé.",
                "Valor del parámetro al cargar el avatar, p. ej. si un toggle empieza activado o desactivado.",
                "Valore del parametro al caricamento dell'avatar, ad es. se un toggle parte attivo o disattivo." } },
            { "paramSynced", new[] { "Synced", "Synchronisiert", "Synchronisé", "Sincronizado", "Sincronizzato" } },
            { "paramSavedTip", new[] {
                "Saved: VRChat remembers the last value across avatar changes and rejoins.",
                "Saved: VRChat merkt sich den letzten Wert über Avatarwechsel und Rejoins hinweg.",
                "Saved : VRChat retient la dernière valeur entre changements d'avatar et reconnexions.",
                "Saved: VRChat recuerda el último valor entre cambios de avatar y reconexiones.",
                "Saved: VRChat ricorda l'ultimo valore tra cambi di avatar e rientri." } },
            { "paramSavedHint", new[] {
                "Saved is on: in VRChat you may keep seeing your last saved value. A new default only takes effect once you reset the avatar in game.",
                "Saved ist an: In VRChat siehst du eventuell weiter deinen zuletzt gespeicherten Wert. Ein neuer Default greift erst, wenn du den Avatar im Spiel zurücksetzt.",
                "Saved est activé : dans VRChat, vous verrez peut-être encore votre dernière valeur sauvegardée. Une nouvelle valeur par défaut ne s'applique qu'après réinitialisation de l'avatar en jeu.",
                "Saved está activado: en VRChat puede que sigas viendo tu último valor guardado. Un nuevo valor por defecto solo se aplica tras reiniciar el avatar en el juego.",
                "Saved è attivo: in VRChat potresti continuare a vedere l'ultimo valore salvato. Un nuovo predefinito si applica solo dopo aver ripristinato l'avatar in gioco." } },
            { "pendIgnore", new[] { "Keep as is", "So lassen", "Laisser ainsi", "Dejar así", "Lascia così" } },
            { "unsyncDone", new[] {
                "{0} parameter(s) set to synced = false ({1} bits freed)",
                "{0} Parameter auf synced = false gesetzt ({1} Bit frei)",
                "{0} paramètre(s) mis à synced = false ({1} bits libérés)",
                "{0} parámetro(s) con synced = false ({1} bits liberados)",
                "{0} parametro/i impostati su synced = false ({1} bit liberati)" } },
            { "noteDriverLocal", new[] {
                "Set by a local-only parameter driver ({0}). Other players only see the change if it stays synced.",
                "Wird von einem Local-Only Parameter Driver gesetzt ({0}). Andere Spieler sehen die Änderung nur, wenn er synchronisiert bleibt.",
                "Défini par un parameter driver local uniquement ({0}). Les autres joueurs ne voient le changement que s'il reste synchronisé.",
                "Lo establece un parameter driver solo local ({0}). Los demás solo verán el cambio si sigue sincronizado.",
                "Impostato da un parameter driver solo locale ({0}). Gli altri giocatori vedono la modifica solo se resta sincronizzato." } },
            { "noteDriver", new[] {
                "Also set by a parameter driver ({0}).",
                "Wird außerdem von einem Parameter Driver gesetzt ({0}).",
                "Également défini par un parameter driver ({0}).",
                "También lo establece un parameter driver ({0}).",
                "Impostato anche da un parameter driver ({0})." } },
            { "noteComponent", new[] {
                "Referenced by a component: {0}. Check whether it still needs sync.",
                "Wird von einer Komponente verwendet: {0}. Prüfe, ob er weiterhin Sync braucht.",
                "Référencé par un composant : {0}. Vérifiez s'il a encore besoin de sync.",
                "Lo usa un componente: {0}. Comprueba si aún necesita sync.",
                "Usato da un componente: {0}. Verifica se serve ancora la sync." } },
            { "noteAnimStays", new[] {
                "Still used in an animator. It keeps working locally with its default value.",
                "Wird noch in einem Animator verwendet. Er bleibt lokal mit seinem Standardwert aktiv.",
                "Encore utilisé dans un animator. Il reste actif localement avec sa valeur par défaut.",
                "Aún se usa en un animator. Sigue activo localmente con su valor por defecto.",
                "Ancora usato in un animator. Resta attivo localmente con il valore predefinito." } },
            { "noteUnusedEverywhere", new[] {
                "Not used anywhere else on the avatar.",
                "Wird sonst nirgends am Avatar verwendet.",
                "N'est utilisé nulle part ailleurs sur l'avatar.",
                "No se usa en ningún otro lugar del avatar.",
                "Non è usato altrove sull'avatar." } },
            { "noteOsc", new[] {
                "Looks like an OSC / face tracking parameter. Those are set from outside and need sync without a menu.",
                "Sieht nach einem OSC- / Face-Tracking-Parameter aus. Solche werden von außen gesetzt und brauchen Sync ohne Menü.",
                "Ressemble à un paramètre OSC / face tracking. Ceux-ci sont définis de l'extérieur et ont besoin de sync sans menu.",
                "Parece un parámetro de OSC / face tracking. Se establecen desde fuera y necesitan sync sin menú.",
                "Sembra un parametro OSC / face tracking. Vengono impostati dall'esterno e richiedono la sync senza menu." } },

            // ---------------------------------------------------------------- context menu / operations
            { "ctxOpen", new[] { "Open sub-menu", "Untermenü öffnen", "Ouvrir le sous-menu", "Abrir submenú", "Apri sottomenu" } },
            { "ctxDuplicate", new[] { "Duplicate", "Duplizieren", "Dupliquer", "Duplicar", "Duplica" } },
            { "ctxCopy", new[] { "Copy", "Kopieren", "Copier", "Copiar", "Copia" } },
            { "ctxCut", new[] { "Cut", "Ausschneiden", "Couper", "Cortar", "Taglia" } },
            { "ctxPaste", new[] { "Paste", "Einfügen", "Coller", "Pegar", "Incolla" } },
            { "ctxEarlier", new[] { "Move counter-clockwise", "Gegen den Uhrzeigersinn", "Déplacer dans le sens antihoraire", "Mover en sentido antihorario", "Sposta in senso antiorario" } },
            { "ctxLater", new[] { "Move clockwise", "Im Uhrzeigersinn", "Déplacer dans le sens horaire", "Mover en sentido horario", "Sposta in senso orario" } },
            { "ctxMoveTo", new[] { "Move to", "Verschieben nach", "Déplacer vers", "Mover a", "Sposta in" } },
            { "ctxDelete", new[] { "Remove", "Entfernen", "Supprimer", "Eliminar", "Rimuovi" } },
            { "ctxNew", new[] { "New entry", "Neuer Eintrag", "Nouvelle entrée", "Nueva entrada", "Nuova voce" } },
            { "noTargets", new[] { "(no other menus)", "(keine anderen Menüs)", "(aucun autre menu)", "(no hay otros menús)", "(nessun altro menu)" } },
            { "newEntry", new[] { "New {0}", "Neu: {0}", "Nouveau {0}", "Nuevo {0}", "Nuovo {0}" } },
            { "addTip", new[] { "Create a new entry in the menu shown in the middle, together with its parameter if you like.", "Legt im mittig angezeigten Menü einen neuen Eintrag an, auf Wunsch gleich mit Parameter.", "Crée une nouvelle entrée dans le menu affiché au centre, avec son paramètre si vous le souhaitez.", "Crea una nueva entrada en el menú mostrado en el centro, con su parámetro si quieres.", "Crea una nuova voce nel menu mostrato al centro, se vuoi insieme al suo parametro." } },
            { "newTitle", new[] { "New menu entry", "Neuer Menüpunkt", "Nouvelle entrée de menu", "Nueva entrada de menú", "Nuova voce di menu" } },
            { "newIn", new[] { "Will be added to: {0} ({1}/{2}). Navigate in the radial view or the tree to pick another menu.", "Wird angelegt in: {0} ({1}/{2}). Über Radialmenü oder Baum kannst du ein anderes Menü wählen.", "Sera ajoutée à : {0} ({1}/{2}). Naviguez dans la vue radiale ou l'arborescence pour choisir un autre menu.", "Se añadirá a: {0} ({1}/{2}). Navega en la vista radial o el árbol para elegir otro menú.", "Verrà aggiunta a: {0} ({1}/{2}). Naviga nella vista radiale o nell'albero per scegliere un altro menu." } },
            { "newParamNew", new[] { "New parameter", "Neuer Parameter", "Nouveau paramètre", "Nuevo parámetro", "Nuovo parametro" } },
            { "newParamExisting", new[] { "Existing parameter", "Vorhandener Parameter", "Paramètre existant", "Parámetro existente", "Parametro esistente" } },
            { "newParamName", new[] { "Parameter name", "Parametername", "Nom du paramètre", "Nombre del parámetro", "Nome del parametro" } },
            { "newParamType", new[] { "Parameter type", "Parametertyp", "Type de paramètre", "Tipo de parámetro", "Tipo di parametro" } },
            { "newDefaultTip", new[] { "Value the parameter has when the avatar is loaded or reset. For a toggle: on = active from the start.", "Wert, den der Parameter beim Laden oder Zurücksetzen des Avatars hat. Bei einem Toggle: an = von Anfang an aktiv.", "Valeur du paramètre au chargement ou à la réinitialisation de l'avatar. Pour un toggle : activé = actif dès le départ.", "Valor del parámetro al cargar o reiniciar el avatar. Para un toggle: activado = activo desde el inicio.", "Valore del parametro al caricamento o reset dell'avatar. Per un toggle: attivo = attivo fin dall'inizio." } },
            { "newSyncedTip", new[] { "Other players see the value. Costs sync bits.", "Andere Spieler sehen den Wert. Kostet Sync-Bits.", "Les autres joueurs voient la valeur. Coûte des bits de synchronisation.", "Los demás jugadores ven el valor. Cuesta bits de sincronización.", "Gli altri giocatori vedono il valore. Costa bit di sincronizzazione." } },
            { "newSavedTip", new[] { "VRChat keeps the last value across avatar switches and restarts.", "VRChat behält den letzten Wert über Avatarwechsel und Neustarts.", "VRChat conserve la dernière valeur entre changements d'avatar et redémarrages.", "VRChat conserva el último valor entre cambios de avatar y reinicios.", "VRChat mantiene l'ultimo valore tra cambi di avatar e riavvii." } },
            { "newCost", new[] { "Uses {0} sync bit(s), afterwards {1}/{2} in use.", "Belegt {0} Sync-Bit(s), danach {1}/{2} belegt.", "Utilise {0} bit(s) de synchronisation, ensuite {1}/{2} utilisés.", "Usa {0} bit(s) de sincronización, después {1}/{2} en uso.", "Usa {0} bit di sincronizzazione, poi {1}/{2} in uso." } },
            { "newCostLocal", new[] { "Not synced: uses no sync bits, only you see the change.", "Nicht synchronisiert: belegt keine Sync-Bits, nur du siehst die Änderung.", "Non synchronisé : n'utilise aucun bit, vous seul voyez le changement.", "No sincronizado: no usa bits, solo tú ves el cambio.", "Non sincronizzato: non usa bit, solo tu vedi il cambiamento." } },
            { "newNoFloatParams", new[] { "The parameter list has no Float parameter. Create a new one instead.", "Die Parameterliste hat keinen Float-Parameter. Lege stattdessen einen neuen an.", "La liste ne contient aucun paramètre Float. Créez-en un nouveau.", "La lista no tiene ningún parámetro Float. Crea uno nuevo.", "L'elenco non ha parametri Float. Creane uno nuovo." } },
            { "newValueTip", new[] { "Value the entry sets the parameter to while it is on.", "Wert, auf den der Eintrag den Parameter setzt, solange er an ist.", "Valeur que l'entrée donne au paramètre tant qu'elle est active.", "Valor que la entrada da al parámetro mientras está activa.", "Valore che la voce assegna al parametro finché è attiva." } },
            { "newSubCreate", new[] { "Create a new sub-menu file", "Neue Untermenü-Datei anlegen", "Créer un nouveau fichier de sous-menu", "Crear un nuevo archivo de submenú", "Crea un nuovo file di sottomenu" } },
            { "newSubCreateTip", new[] { "An empty menu is created next to the current menu file.", "Neben der aktuellen Menüdatei wird ein leeres Menü angelegt.", "Un menu vide est créé à côté du fichier de menu actuel.", "Se crea un menú vacío junto al archivo de menú actual.", "Viene creato un menu vuoto accanto al file di menu attuale." } },
            { "newPuppetHint", new[] { "Set the axis parameters on the right after creating the entry.", "Die Achsen-Parameter stellst du nach dem Anlegen rechts ein.", "Réglez les paramètres des axes à droite après avoir créé l'entrée.", "Configura los parámetros de los ejes a la derecha tras crear la entrada.", "Imposta i parametri degli assi a destra dopo aver creato la voce." } },
            { "newCreate", new[] { "Create", "Anlegen", "Créer", "Crear", "Crea" } },
            { "newCreated", new[] { "Created \"{0}\"", "„{0}“ angelegt", "« {0} » créé", "\"{0}\" creado", "\"{0}\" creato" } },
            { "errNoParamsAsset", new[] { "The avatar has no parameter file, so no parameter can be created.", "Der Avatar hat keine Parameterdatei, daher kann kein Parameter angelegt werden.", "L'avatar n'a pas de fichier de paramètres, aucun paramètre ne peut être créé.", "El avatar no tiene archivo de parámetros, no se puede crear ninguno.", "L'avatar non ha un file di parametri, quindi non se ne possono creare." } },
            { "errParamEmpty", new[] { "Enter a parameter name.", "Gib einen Parameternamen ein.", "Saisissez un nom de paramètre.", "Introduce un nombre de parámetro.", "Inserisci un nome di parametro." } },
            { "errParamBuiltIn", new[] { "This name is reserved by VRChat.", "Dieser Name ist von VRChat reserviert.", "Ce nom est réservé par VRChat.", "Este nombre está reservado por VRChat.", "Questo nome è riservato da VRChat." } },
            { "errParamExists", new[] { "A parameter with this name already exists. Pick it under \"Existing parameter\" or choose another name.", "Ein Parameter mit diesem Namen existiert schon. Wähle ihn unter „Vorhandener Parameter“ oder nimm einen anderen Namen.", "Un paramètre portant ce nom existe déjà. Choisissez-le sous « Paramètre existant » ou prenez un autre nom.", "Ya existe un parámetro con este nombre. Elígelo en \"Parámetro existente\" o usa otro nombre.", "Esiste già un parametro con questo nome. Sceglilo in \"Parametro esistente\" o usa un altro nome." } },
            { "errOverBudget", new[] { "Not enough free sync bits ({0} needed, {1} free). Turn off Synced or free some bits first.", "Nicht genug freie Sync-Bits ({0} nötig, {1} frei). Schalte Synchronisiert aus oder gib erst Bits frei.", "Pas assez de bits libres ({0} nécessaires, {1} libres). Désactivez Synchronisé ou libérez des bits.", "No hay suficientes bits libres ({0} necesarios, {1} libres). Desactiva Sincronizado o libera bits.", "Bit liberi insufficienti ({0} necessari, {1} liberi). Disattiva Sincronizzato o libera dei bit." } },
            { "errPickParam", new[] { "Choose a parameter.", "Wähle einen Parameter.", "Choisissez un paramètre.", "Elige un parámetro.", "Scegli un parametro." } },
            { "errPickSub", new[] { "Choose a sub-menu or create a new one.", "Wähle ein Untermenü oder lege ein neues an.", "Choisissez un sous-menu ou créez-en un nouveau.", "Elige un submenú o crea uno nuevo.", "Scegli un sottomenu o creane uno nuovo." } },
            { "copySuffix", new[] { " (copy)", " (Kopie)", " (copie)", " (copia)", " (copia)" } },
            { "menuFull", new[] { "This menu already has 8 entries.", "Dieses Menü hat bereits 8 Einträge.", "Ce menu a déjà 8 entrées.", "Este menú ya tiene 8 entradas.", "Questo menu ha già 8 voci." } },
            { "moveCycle", new[] {
                "A sub-menu cannot be moved into itself.",
                "Ein Untermenü kann nicht in sich selbst verschoben werden.",
                "Un sous-menu ne peut pas être déplacé dans lui-même.",
                "Un submenú no se puede mover dentro de sí mismo.",
                "Un sottomenu non può essere spostato dentro sé stesso." } },
            { "moved", new[] { "Moved \"{0}\"", "\"{0}\" verschoben", "« {0} » déplacé", "\"{0}\" movido", "\"{0}\" spostato" } },
            { "undoEdit", new[] { "Edit menu entry", "Menüpunkt bearbeiten", "Modifier l'entrée", "Editar entrada", "Modifica voce" } },
            { "undoAdd", new[] { "Add menu entry", "Menüpunkt hinzufügen", "Ajouter une entrée", "Añadir entrada", "Aggiungi voce" } },
            { "undoPaste", new[] { "Paste menu entry", "Menüpunkt einfügen", "Coller l'entrée", "Pegar entrada", "Incolla voce" } },
            { "undoDuplicate", new[] { "Duplicate menu entry", "Menüpunkt duplizieren", "Dupliquer l'entrée", "Duplicar entrada", "Duplica voce" } },
            { "undoDelete", new[] { "Remove menu entry", "Menüpunkt entfernen", "Supprimer l'entrée", "Eliminar entrada", "Rimuovi voce" } },
            { "undoReorder", new[] { "Reorder menu", "Menü sortieren", "Réordonner le menu", "Reordenar menú", "Riordina menu" } },
            { "undoMove", new[] { "Move menu entry", "Menüpunkt verschieben", "Déplacer l'entrée", "Mover entrada", "Sposta voce" } },
            { "undoUnsync", new[] { "Stop syncing parameter", "Parameter-Sync abschalten", "Désynchroniser le paramètre", "Desactivar sync del parámetro", "Disattiva sync del parametro" } },
            { "undoSync", new[] { "Sync parameter", "Parameter synchronisieren", "Synchroniser le paramètre", "Sincronizar parámetro", "Sincronizza parametro" } },
            { "undoAddParam", new[] { "Add parameter", "Parameter hinzufügen", "Ajouter un paramètre", "Añadir parámetro", "Aggiungi parametro" } },
            { "undoRemoveParam", new[] { "Remove parameters", "Parameter entfernen", "Supprimer des paramètres", "Eliminar parámetros", "Rimuovi parametri" } },

            // ---------------------------------------------------------------- parameters tab
            { "noParams", new[] {
                "No expression parameters assigned.",
                "Keine Expression-Parameter zugewiesen.",
                "Aucun paramètre d'expression assigné.",
                "No hay parámetros de expresión asignados.",
                "Nessun parametro delle espressioni assegnato." } },
            { "bits", new[] {
                "Sync: {0} / {1} bits used ({2} free)",
                "Sync: {0} / {1} Bit belegt ({2} frei)",
                "Sync : {0} / {1} bits utilisés ({2} libres)",
                "Sync: {0} / {1} bits usados ({2} libres)",
                "Sync: {0} / {1} bit usati ({2} liberi)" } },
            { "paramsIntro", new[] {
                "{0} synced parameter(s) with {1} bits are not used by any menu entry. Check them below; some may still be needed (OSC, parameter drivers, other tools).",
                "{0} synchronisierte(r) Parameter mit {1} Bit wird von keinem Menüpunkt verwendet. Prüfe sie unten; manche werden evtl. trotzdem gebraucht (OSC, Parameter Driver, andere Tools).",
                "{0} paramètre(s) synchronisé(s) ({1} bits) ne sont utilisés par aucune entrée de menu. Vérifiez-les ci-dessous ; certains peuvent rester nécessaires (OSC, parameter drivers, autres outils).",
                "{0} parámetro(s) sincronizado(s) con {1} bits no los usa ninguna entrada de menú. Revísalos abajo; algunos pueden seguir siendo necesarios (OSC, parameter drivers, otras herramientas).",
                "{0} parametro/i sincronizzati con {1} bit non sono usati da nessuna voce di menu. Controllali qui sotto; alcuni potrebbero servire comunque (OSC, parameter driver, altri strumenti)." } },
            { "paramsNoScan", new[] {
                "Without an avatar, animators and components are not checked. Assign an avatar for a reliable result.",
                "Ohne Avatar werden Animatoren und Komponenten nicht geprüft. Weise einen Avatar zu, um ein verlässliches Ergebnis zu bekommen.",
                "Sans avatar, les animators et composants ne sont pas vérifiés. Assignez un avatar pour un résultat fiable.",
                "Sin avatar no se revisan animators ni componentes. Asigna un avatar para un resultado fiable.",
                "Senza avatar, animator e componenti non vengono controllati. Assegna un avatar per un risultato affidabile." } },
            { "onlyCandidates", new[] { "Only synced without menu", "Nur synchronisiert ohne Menü", "Seulement synchronisés sans menu", "Solo sincronizados sin menú", "Solo sincronizzati senza menu" } },
            { "colName", new[] { "Name", "Name", "Nom", "Nombre", "Nome" } },
            { "colType", new[] { "Type", "Typ", "Type", "Tipo", "Tipo" } },
            { "colSynced", new[] { "Synced", "Synced", "Synced", "Synced", "Synced" } },
            { "colSaved", new[] { "Saved", "Saved", "Saved", "Saved", "Saved" } },
            { "colBits", new[] { "Bits", "Bit", "Bits", "Bits", "Bit" } },
            { "colMenu", new[] { "Menu", "Menü", "Menu", "Menú", "Menu" } },
            { "colAnim", new[] { "Animator", "Animator", "Animator", "Animator", "Animator" } },
            { "colStatus", new[] { "Status", "Status", "Statut", "Estado", "Stato" } },
            { "stLocal", new[] { "local (no sync bits)", "lokal (keine Sync-Bits)", "local (pas de bits de sync)", "local (sin bits de sync)", "locale (nessun bit di sync)" } },
            { "stLocalTip", new[] {
                "Not synced. Other players always see the default value.",
                "Nicht synchronisiert. Andere Spieler sehen immer den Standardwert.",
                "Non synchronisé. Les autres joueurs voient toujours la valeur par défaut.",
                "No sincronizado. Los demás siempre ven el valor por defecto.",
                "Non sincronizzato. Gli altri giocatori vedono sempre il valore predefinito." } },
            { "stInMenu", new[] { "used in the menu", "im Menü verwendet", "utilisé dans le menu", "usado en el menú", "usato nel menu" } },
            { "stNoMenu", new[] { "no menu entry: can be unsynced", "kein Menüpunkt: kann entsynchronisiert werden", "aucune entrée : peut être désynchronisé", "sin entrada: se puede desincronizar", "nessuna voce: può essere desincronizzato" } },
            { "stUnused", new[] { "completely unused", "komplett unbenutzt", "totalement inutilisé", "totalmente sin usar", "del tutto inutilizzato" } },
            { "stCaution", new[] { "no menu entry, but careful (hover)", "kein Menüpunkt, aber Vorsicht (Maus drüber)", "aucune entrée, mais attention (survol)", "sin entrada, pero cuidado (pasa el ratón)", "nessuna voce, ma attenzione (passa il mouse)" } },
            { "selectSafe", new[] { "Select safe candidates", "Sichere Kandidaten auswählen", "Sélectionner les candidats sûrs", "Seleccionar candidatos seguros", "Seleziona candidati sicuri" } },
            { "selectSafeTip", new[] {
                "Selects synced parameters without a menu entry and without warnings.",
                "Wählt synchronisierte Parameter ohne Menüpunkt und ohne Warnhinweis aus.",
                "Sélectionne les paramètres synchronisés sans entrée de menu et sans avertissement.",
                "Selecciona parámetros sincronizados sin entrada de menú y sin advertencias.",
                "Seleziona i parametri sincronizzati senza voce di menu e senza avvisi." } },
            { "selectNone", new[] { "Select none", "Auswahl aufheben", "Tout désélectionner", "Quitar selección", "Deseleziona" } },
            { "unsyncChecked", new[] {
                "Set {0} to synced = false (frees {1} bits)",
                "{0} auf synced = false setzen ({1} Bit frei)",
                "Mettre {0} à synced = false (libère {1} bits)",
                "Poner {0} en synced = false (libera {1} bits)",
                "Imposta {0} su synced = false (libera {1} bit)" } },
            { "removeChecked", new[] { "Delete {0} from the list…", "{0} aus der Liste löschen…", "Supprimer {0} de la liste…", "Eliminar {0} de la lista…", "Elimina {0} dall'elenco…" } },
            { "removeConfirm", new[] {
                "Delete {0} parameter(s) from the parameter file?\n\n{1}\n\nYou can undo this with Ctrl+Z, and a backup is made first.",
                "{0} Parameter aus der Parameterdatei löschen?\n\n{1}\n\nDu kannst das mit Strg+Z rückgängig machen, außerdem wird vorher ein Backup angelegt.",
                "Supprimer {0} paramètre(s) du fichier ?\n\n{1}\n\nAnnulable avec Ctrl+Z, et une sauvegarde est faite avant.",
                "¿Eliminar {0} parámetro(s) del archivo?\n\n{1}\n\nSe puede deshacer con Ctrl+Z y antes se crea una copia de seguridad.",
                "Eliminare {0} parametro/i dal file?\n\n{1}\n\nPuoi annullare con Ctrl+Z e prima viene creato un backup." } },
            { "removeStillUsed", new[] {
                "Warning: still used in the menu or an animator: {0}",
                "Achtung: noch im Menü oder in einem Animator verwendet: {0}",
                "Attention : encore utilisé dans le menu ou un animator : {0}",
                "Atención: aún se usa en el menú o en un animator: {0}",
                "Attenzione: ancora usato nel menu o in un animator: {0}" } },
            { "remove", new[] { "Delete", "Löschen", "Supprimer", "Eliminar", "Elimina" } },
            { "removed", new[] { "{0} parameter(s) deleted", "{0} Parameter gelöscht", "{0} paramètre(s) supprimé(s)", "{0} parámetro(s) eliminado(s)", "{0} parametro/i eliminati" } },


            // ---------------------------------------------------------------- menus added during the build
            { "pvBadge", new[] { "Preview", "Vorschau", "Aperçu", "Vista previa", "Anteprima" } },
            { "pvBanner", new[] {
                "Added during the build: {0}. These menu entries are shown in purple as a preview; the uploaded menu may differ slightly.",
                "Kommt erst beim Build dazu: {0}. Diese Menüpunkte sind lila als Vorschau eingeblendet; das hochgeladene Menü kann leicht abweichen.",
                "Ajouté lors du build : {0}. Ces entrées sont affichées en violet comme aperçu ; le menu envoyé peut légèrement différer.",
                "Se añade al compilar: {0}. Estas entradas se muestran en morado como vista previa; el menú subido puede variar un poco.",
                "Aggiunto durante la build: {0}. Queste voci sono mostrate in viola come anteprima; il menu caricato può differire leggermente." } },
            { "pvNoSps", new[] {
                "Note: VRCFury's SPS menu is not shown in the preview.",
                "Hinweis: Das SPS-Menü von VRCFury ist in der Vorschau nicht zu sehen.",
                "Remarque : le menu SPS de VRCFury n'apparaît pas dans l'aperçu.",
                "Nota: el menú SPS de VRCFury no se muestra en la vista previa.",
                "Nota: il menu SPS di VRCFury non è visibile nell'anteprima." } },
            { "pvShow", new[] { "Show preview", "Vorschau zeigen", "Voir l'aperçu", "Ver vista previa", "Mostra anteprima" } },
            { "pvShowTip", new[] {
                "Show or hide the menu entries that other tools add during the build.",
                "Menüpunkte ein- oder ausblenden, die andere Tools erst beim Build hinzufügen.",
                "Afficher ou masquer les entrées ajoutées par d'autres outils lors du build.",
                "Mostrar u ocultar las entradas que otras herramientas añaden al compilar.",
                "Mostra o nasconde le voci che altri strumenti aggiungono durante la build." } },
            { "pvBits", new[] { "  (+{0} at build)", "  (+{0} beim Build)", "  (+{0} au build)", "  (+{0} al compilar)", "  (+{0} in build)" } },
            { "pvBitsTip", new[] {
                "VRCFury and Modular Avatar add about {0} more sync bits during the build (estimate).",
                "VRCFury und Modular Avatar fügen beim Build etwa {0} weitere Sync-Bits hinzu (Schätzung).",
                "VRCFury et Modular Avatar ajoutent environ {0} bits de synchronisation lors du build (estimation).",
                "VRCFury y Modular Avatar añaden unos {0} bits más al compilar (estimación).",
                "VRCFury e Modular Avatar aggiungono circa {0} bit in più durante la build (stima)." } },
            { "pvCount", new[] { "  + {0} preview", "  + {0} Vorschau", "  + {0} aperçu", "  + {0} vista previa", "  + {0} anteprima" } },
            { "pvTitle", new[] {
                "Preview – added by {0} during the build", "Vorschau – kommt beim Build durch {0} dazu",
                "Aperçu – ajouté par {0} lors du build", "Vista previa – {0} lo añade al compilar", "Anteprima – aggiunto da {0} durante la build" } },
            { "pvInside", new[] {
                "Menu added by {0} during the build", "Menü, das {0} beim Build hinzufügt",
                "Menu ajouté par {0} lors du build", "Menú que {0} añade al compilar", "Menu aggiunto da {0} durante la build" } },
            { "pvReadOnly", new[] {
                "Comes from \"{0}\" and is only added during the build. Preview only, cannot be edited here.",
                "Stammt aus „{0}“ und kommt erst beim Build dazu. Nur Vorschau, hier nicht bearbeitbar.",
                "Provient de « {0} » et n'est ajouté qu'au build. Aperçu seulement, non modifiable ici.",
                "Procede de \"{0}\" y solo se añade al compilar. Solo vista previa, no se puede editar aquí.",
                "Proviene da \"{0}\" e viene aggiunto solo durante la build. Solo anteprima, non modificabile qui." } },
            { "pvPage", new[] { "  ·  page {0}/{1}", "  ·  Seite {0}/{1}", "  ·  page {0}/{1}", "  ·  página {0}/{1}", "  ·  pagina {0}/{1}" } },
            { "pvBlocked", new[] { "Preview only, cannot be edited", "Nur Vorschau, nicht bearbeitbar", "Aperçu seulement, non modifiable", "Solo vista previa, no editable", "Solo anteprima, non modificabile" } },
            { "pvChanges", new[] { "{0} menu change(s) [VRCFury]", "{0} Menü-Änderung(en) [VRCFury]", "{0} modification(s) du menu [VRCFury]", "{0} cambio(s) de menú [VRCFury]", "{0} modifica/che al menu [VRCFury]" } },
            { "pvMovedTitle", new[] {
                "Preview – moved here by {0} during the build", "Vorschau – wird beim Build durch {0} hierher verschoben",
                "Aperçu – déplacé ici par {0} lors du build", "Vista previa – {0} lo mueve aquí al compilar", "Anteprima – spostato qui da {0} durante la build" } },
            { "pvMovedHere", new[] {
                "This is an entry of your own menu. Edit it at its original place: {0}",
                "Das ist ein Punkt aus deinem eigenen Menü. Bearbeiten kannst du ihn an seinem ursprünglichen Platz: {0}",
                "C'est une entrée de votre propre menu. Modifiez-la à son emplacement d'origine : {0}",
                "Es una entrada de tu propio menú. Edítala en su lugar original: {0}",
                "È una voce del tuo menu. Modificala nella posizione originale: {0}" } },
            { "pvMoved", new[] {
                "VRCFury moves this entry during the build: {0}", "VRCFury verschiebt diesen Punkt beim Build: {0}",
                "VRCFury déplace cette entrée lors du build : {0}", "VRCFury mueve esta entrada al compilar: {0}", "VRCFury sposta questa voce durante la build: {0}" } },
            { "pvRenamed", new[] {
                "VRCFury renames this entry during the build: {0}", "VRCFury benennt diesen Punkt beim Build um: {0}",
                "VRCFury renomme cette entrée lors du build : {0}", "VRCFury renombra esta entrada al compilar: {0}", "VRCFury rinomina questa voce durante la build: {0}" } },
            { "pvRemoved", new[] {
                "VRCFury removes this entry during the build.", "VRCFury entfernt diesen Punkt beim Build.",
                "VRCFury supprime cette entrée lors du build.", "VRCFury elimina esta entrada al compilar.", "VRCFury rimuove questa voce durante la build." } },
            { "pvRemovedShort", new[] { "removed at build", "entfällt beim Build", "supprimé au build", "se elimina al compilar", "rimosso in build" } },
            { "pvSelect", new[] { "Select object", "Objekt auswählen", "Sélectionner l'objet", "Seleccionar objeto", "Seleziona oggetto" } },
            { "pvSelectTip", new[] {
                "Selects the object in the scene that adds these entries.", "Wählt das Objekt in der Szene aus, das diese Einträge hinzufügt.",
                "Sélectionne l'objet de la scène qui ajoute ces entrées.", "Selecciona el objeto de la escena que añade estas entradas.", "Seleziona l'oggetto nella scena che aggiunge queste voci." } },
            { "pvParamMissing", new[] {
                "\"{0}\" is not in the parameter list of \"{1}\".", "„{0}“ steht nicht in der Parameterliste von „{1}“.",
                "« {0} » n'est pas dans la liste de paramètres de « {1} ».", "\"{0}\" no está en la lista de parámetros de \"{1}\".", "\"{0}\" non è nell'elenco parametri di \"{1}\"." } },

            // ---------------------------------------------------------------- backups tab
            { "backupEnabled", new[] {
                "Back up menu and parameter files before the first change",
                "Menü- und Parameterdateien vor der ersten Änderung sichern",
                "Sauvegarder les fichiers menu et paramètres avant la première modification",
                "Copiar los archivos de menú y parámetros antes del primer cambio",
                "Salva i file di menu e parametri prima della prima modifica" } },
            { "backupInfo", new[] {
                "Backups are stored outside of Assets, so Unity does not import them:\n{0}\nRestoring copies the files back. GUIDs and references stay intact.",
                "Backups liegen außerhalb von Assets, damit Unity sie nicht importiert:\n{0}\nBeim Wiederherstellen werden die Dateien zurückkopiert. GUIDs und Verweise bleiben erhalten.",
                "Les sauvegardes sont hors d'Assets, Unity ne les importe donc pas :\n{0}\nLa restauration recopie les fichiers. Les GUID et références restent intacts.",
                "Las copias se guardan fuera de Assets para que Unity no las importe:\n{0}\nAl restaurar se copian de vuelta. Los GUID y referencias se mantienen.",
                "I backup sono fuori da Assets, così Unity non li importa:\n{0}\nIl ripristino ricopia i file. GUID e riferimenti restano intatti." } },
            { "refresh", new[] { "Refresh", "Aktualisieren", "Actualiser", "Actualizar", "Aggiorna" } },
            { "openFolder", new[] { "Open backup folder", "Backup-Ordner öffnen", "Ouvrir le dossier", "Abrir carpeta", "Apri cartella" } },
            { "noBackups", new[] { "No backups yet.", "Noch keine Backups.", "Aucune sauvegarde pour l'instant.", "Aún no hay copias.", "Nessun backup ancora." } },
            { "restore", new[] { "Restore", "Wiederherstellen", "Restaurer", "Restaurar", "Ripristina" } },
            { "show", new[] { "Show", "Zeigen", "Afficher", "Mostrar", "Mostra" } },
            { "restoreConfirm", new[] {
                "Restore the backup from {0}?\n\n{1}\n\nThe current state is backed up first.",
                "Backup vom {0} wiederherstellen?\n\n{1}\n\nDer aktuelle Stand wird vorher gesichert.",
                "Restaurer la sauvegarde du {0} ?\n\n{1}\n\nL'état actuel est sauvegardé avant.",
                "¿Restaurar la copia del {0}?\n\n{1}\n\nAntes se guarda el estado actual.",
                "Ripristinare il backup del {0}?\n\n{1}\n\nLo stato attuale viene salvato prima." } },
            { "restored", new[] { "Backup restored", "Backup wiederhergestellt", "Sauvegarde restaurée", "Copia restaurada", "Backup ripristinato" } },
        };
    }
}
