// Net.Code.DiffMatchPatch playground: the C# editor (CodeMirror 6, vendored in ../lib/codemirror, see tools/playground-editor).
// The code goes to .NET on every change (EditorBridge.TextChanged); Ctrl+Enter runs it (EditorBridge.Run). The
// compiler's errors and warnings come back through showDiagnostics and are shown as markers.
import {
  EditorState, EditorView, keymap, lineNumbers, highlightActiveLine, highlightActiveLineGutter, highlightSpecialChars,
  drawSelection, defaultKeymap, history, historyKeymap, searchKeymap, highlightSelectionMatches, closeBrackets,
  closeBracketsKeymap, lintKeymap, lintGutter, setDiagnostics, StreamLanguage, syntaxHighlighting, indentOnInput,
  bracketMatching, classHighlighter, csharp, json,
} from "../lib/codemirror/editor.js";

let bridge = null;
let view = null;
let setting = false;

// The site's colours (CSS variables), so the light/dark switch needs no script.
const theme = EditorView.theme({
  "&": {
    color: "var(--code-text)", backgroundColor: "var(--code-bg)", border: "1px solid var(--line)", borderRadius: "8px",
    fontSize: ".84rem", height: "100%",
  },
  "&.cm-focused": { outline: "none", borderColor: "var(--accent)" },
  ".cm-scroller": { fontFamily: "var(--mono)", lineHeight: "1.55", fontVariantLigatures: "none" },
  ".cm-content": { caretColor: "var(--code-text)", padding: ".55rem 0" },
  ".cm-cursor, .cm-dropCursor": { borderLeftColor: "var(--code-text)" },
  ".cm-gutters": { backgroundColor: "transparent", color: "var(--code-dim)", border: "none", borderRadius: "8px 0 0 8px" },
  ".cm-activeLine, .cm-activeLineGutter": { backgroundColor: "var(--code-line)" },
  "&.cm-focused > .cm-scroller > .cm-selectionLayer .cm-selectionBackground, .cm-selectionBackground, ::selection": {
    backgroundColor: "color-mix(in srgb, var(--accent) 35%, transparent)",
  },
  ".cm-tooltip": { backgroundColor: "var(--panel)", color: "var(--text)", border: "1px solid var(--line-strong)", borderRadius: "6px" },
  ".cm-panels": { backgroundColor: "var(--panel)", color: "var(--text)" },
});

// A diagnostic's range (1-based line and UTF-16 column, end exclusive) as offsets in the editor; at least one
// character, so a marker at the end of a line still shows.
function offsets(doc, item) {
  const position = (number, column) => {
    const line = doc.line(Math.min(Math.max(number, 1), doc.lines));
    return Math.min(line.from + Math.max(column, 1) - 1, line.to);
  };
  const from = position(item.line, item.column);
  let to = Math.max(from, position(item.endLine, item.endColumn));
  if (to === from) to = Math.min(from + 1, doc.length);
  return { from, to };
}

/** Creates the editor in its host, with the code .NET has (a sample or a share link). */
export function create(dotnet, code) {
  bridge = dotnet;
  view?.destroy();
  view = new EditorView({
    parent: document.getElementById("code-editor"),
    state: EditorState.create({
      doc: code,
      extensions: [
        lineNumbers(), highlightActiveLineGutter(), highlightSpecialChars(), history(), drawSelection(),
        indentOnInput(), syntaxHighlighting(classHighlighter), bracketMatching(), closeBrackets(),
        highlightActiveLine(), highlightSelectionMatches(), lintGutter(), theme,
        StreamLanguage.define(csharp),
        // Tab is left to the browser, so the keyboard can always leave the editor.
        keymap.of([
          { key: "Mod-Enter", run: () => { bridge?.invokeMethodAsync("Run"); return true; } },
          ...closeBracketsKeymap, ...defaultKeymap, ...searchKeymap, ...historyKeymap, ...lintKeymap,
        ]),
        EditorView.contentAttributes.of({ "aria-labelledby": "code-label" }),
        EditorView.updateListener.of(update => {
          // Markers move with the text until the next run replaces them.
          if (update.docChanged && !setting) bridge?.invokeMethodAsync("TextChanged", update.state.doc.toString());
        }),
      ],
    }),
  });
}

/** Replaces the code (a sample was picked) without reporting it back as an edit. */
export function setText(code) {
  if (!view || view.state.doc.toString() === code) return;
  setting = true;
  try {
    view.dispatch({ changes: { from: 0, to: view.state.doc.length, insert: code }, selection: { anchor: 0 } });
    view.dispatch(setDiagnostics(view.state, []));
  } finally {
    setting = false;
  }
}

/**
 * Shows the compiler's errors and warnings as markers, when the code is still the code they were found in:
 * diagnostics is a JSON array of { id, error, line, column, endLine, endColumn, message }.
 */
export function showDiagnostics(code, diagnostics) {
  if (!view || view.state.doc.toString() !== code) return;
  const doc = view.state.doc;
  const markers = JSON.parse(diagnostics).map(item => ({
    ...offsets(doc, item),
    severity: item.error ? "error" : "warning",
    source: item.id,
    message: item.message,
  }));
  view.dispatch(setDiagnostics(view.state, markers));
}

/** Puts the cursor on a line (a diagnostic in the list was clicked). */
export function goTo(number, column) {
  if (!view) return;
  const line = view.state.doc.line(Math.min(Math.max(number, 1), view.state.doc.lines));
  view.dispatch({ selection: { anchor: Math.min(line.from + Math.max(column, 1) - 1, line.to) }, scrollIntoView: true });
  view.focus();
}

export function dispose() {
  view?.destroy();
  view = bridge = null;
}

// The Visual mode's text editors: plain text, or JSON for the Review tab's agent document, one per host element.
// Each reports its text to its own TextEditorBridge on every change.
const texts = new Map();

/** Creates a text editor in the element with this id; language is "text" or "json". */
export function createText(dotnet, id, text, language, label) {
  disposeText(id);
  const entry = { dotnet, setting: false, view: null };
  entry.view = new EditorView({
    parent: document.getElementById(id),
    state: EditorState.create({
      doc: text,
      extensions: [
        lineNumbers(), highlightActiveLineGutter(), highlightSpecialChars(), history(), drawSelection(),
        highlightActiveLine(), highlightSelectionMatches(), theme, EditorView.lineWrapping,
        ...(language === "json" ? [json(), syntaxHighlighting(classHighlighter), bracketMatching(), closeBrackets()] : []),
        keymap.of([...closeBracketsKeymap, ...defaultKeymap, ...searchKeymap, ...historyKeymap]),
        EditorView.contentAttributes.of({ "aria-label": label }),
        EditorView.updateListener.of(update => {
          if (update.docChanged && !entry.setting) entry.dotnet.invokeMethodAsync("TextChanged", update.state.doc.toString());
        }),
      ],
    }),
  });
  texts.set(id, entry);
}

/** Replaces a text editor's text (a sample was picked) without reporting it back as an edit. */
export function setTextOf(id, text) {
  const entry = texts.get(id);
  if (!entry || entry.view.state.doc.toString() === text) return;
  entry.setting = true;
  try {
    entry.view.dispatch({ changes: { from: 0, to: entry.view.state.doc.length, insert: text } });
  } finally {
    entry.setting = false;
  }
}

/** The selection of a text editor as [start, end] offsets (UTF-16), for the Review tab's brief ranges. */
export function selectionOf(id) {
  const range = texts.get(id)?.view.state.selection.main;
  return range ? [range.from, range.to] : [0, 0];
}

export function disposeText(id) {
  texts.get(id)?.view.destroy();
  texts.delete(id);
}
