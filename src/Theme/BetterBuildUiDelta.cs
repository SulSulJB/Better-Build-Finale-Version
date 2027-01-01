// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

/*
 * Better Build - its changes to the game's screens, applied to the layout the game really
 * loads (docs/ui_compat/README.md).
 *
 * Better Build no longer ships copies of the game's layouts (Buy, Build, Create-a-Style,
 * Edit Town, the catalog grids and cells): the game loads its own, or the installed interface
 * mod's, with all its pictures and colours. What Better Build's copies changed (positions,
 * a few properties, the white icons of the filter buttons, the catalog grids' sizes, and the
 * windows Better Build adds) is applied here, to the windows the game made: the operations of
 * BetterBuildUiDeltaData, written by tools/ui_delta_build.py.
 *
 * When (the hooks: BetterBuildUiDeltaHooks): at the start of the screen's own Init, before
 * the game's code looks at its windows; for a catalog cell, when the cell is put in its grid.
 * Only Better Build's screens are touched: nothing here runs for another window of the game.
 *
 * A window the installed layout does not have (an interface mod that changed the screen):
 * that operation is skipped and noted in the log; nothing else stops. Applying
 * twice changes nothing (sizes and properties are set, not added; a window Better Build adds
 * is not added again when its ID is already there).
 *
 * Pixels (an Area, a cell size) are Better Build's design values: they go through UIScale, as
 * Tiny UI Fix scales the layouts.
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    internal static class BetterBuildUiDelta
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // The property of a window that holds its drawing (FillDrawable, ButtonDrawable...).
        private const uint DrawingProperty = 0xEEC1B007U;

        // The catalog grid's own window (ExpandableCatalogGrid's sub-layout): the windows of
        // ControlID 0x200-0x2FF are shown when the grid is opened, 0x300-0x3FF when closed.
        private const uint GridSubLayoutId = 0x0A5FE3B0U;

        // ------------------------------------------------------------ parsed operations

        private sealed class Op
        {
            internal string Text;
            internal string[] F;
            internal char Kind;
            internal uint[] Ids;      // the path: ControlIDs ...
            internal int[] Nth;       // ... and which of the brothers with that ID
            internal float[] Numbers; // A: the Area
            internal Op[] Grid;       // G: the grid's operations
        }

        private static readonly Dictionary<string, Op[]> sParsed = new Dictionary<string, Op[]>();

        private static Op[] Parsed(Dictionary<string, string[]> table, string key)
        {
            string cacheKey = (ReferenceEquals(table, BetterBuildUiDeltaData.Grids) ? "G:" : ReferenceEquals(table, BetterBuildUiDeltaData.Cells) ? "C:" : "S:") + key;
            Op[] ops;
            if (sParsed.TryGetValue(cacheKey, out ops))
            {
                return ops;
            }
            string[] texts;
            if (!table.TryGetValue(key, out texts))
            {
                sParsed[cacheKey] = null;
                return null;
            }
            List<Op> list = new List<Op>(texts.Length);
            List<Op> grids = new List<Op>();
            foreach (string text in texts)
            {
                Op op = new Op();
                op.Text = text;
                op.F = text.Split('|');
                op.Kind = op.F[0][0];
                ParsePath(op.F[1], out op.Ids, out op.Nth);
                if (op.Kind == 'A')
                {
                    op.Numbers = Floats(op.F[2]);
                }
                else if (op.Kind == 'G')
                {
                    op.Grid = Parsed(BetterBuildUiDeltaData.Grids, op.F[2]);
                    grids.Add(op);
                    continue;
                }
                list.Add(op);
            }
            // A catalog grid's own windows are changed first, as its layout loaded them,
            // then the screen's operations (the grid's size among them).
            grids.AddRange(list);
            ops = grids.ToArray();
            sParsed[cacheKey] = ops;
            return ops;
        }

        private static void ParsePath(string path, out uint[] ids, out int[] nth)
        {
            if (path.Length == 0)
            {
                ids = new uint[0];
                nth = new int[0];
                return;
            }
            string[] tokens = path.Split('/');
            ids = new uint[tokens.Length];
            nth = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                int hash = tokens[i].IndexOf('#');
                ids[i] = Convert.ToUInt32(tokens[i].Substring(0, hash), 16);
                nth[i] = int.Parse(tokens[i].Substring(hash + 1), CultureInfo.InvariantCulture);
            }
        }

        // ------------------------------------------------------------ screens

        // The last window each screen was applied to (a handle the game gives again to a new
        // window is a new object: done again).
        private static readonly Dictionary<string, WindowBase> sDone = new Dictionary<string, WindowBase>();
        private static readonly Dictionary<string, uint> sDoneHandle = new Dictionary<string, uint>();

        // While Better Build loads a layout of its own here: nothing of ours calls back in.
        private static int sBusy;

        /// <summary>
        /// Applies Better Build's changes to a screen the game has just made (key: a screen of
        /// BetterBuildUiDeltaData). Once per window; never throws.
        /// </summary>
        internal static void Screen(string key, WindowBase root)
        {
            if (root == null || sBusy > 0)
            {
                return;
            }
            try
            {
                uint handle = BetterBuildBorrow.Handle(root);
                WindowBase done;
                uint doneHandle;
                if (sDone.TryGetValue(key, out done) && ReferenceEquals(done, root)
                    && sDoneHandle.TryGetValue(key, out doneHandle) && doneHandle == handle)
                {
                    return;
                }
                Op[] ops = Parsed(BetterBuildUiDeltaData.Screens, key);
                if (ops == null)
                {
                    return;
                }
                sDone[key] = root;
                sDoneHandle[key] = handle;
                sBusy++;
                try
                {
                    Run run = new Run(key, root);
                    run.Apply(ops);
                    run.Report();
                }
                finally
                {
                    sBusy--;
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Error("BetterBuildUiDelta " + key, bbError);
            }
        }

        // ------------------------------------------------------------ catalog cells

        private sealed class CellKind
        {
            internal string Name;
            internal int Count;
            internal uint First;
            internal uint Last;
            internal Op[] Ops;
        }

        private static CellKind[] sCells;
        private static readonly WindowBase[] sChildren = new WindowBase[32];

        /// <summary>
        /// Applies Better Build's changes to a catalog cell of Buy, Build, Edit Town or
        /// Create-a-Style (the caller knows the grid is one of them). The cell's layout is
        /// known by its windows: their number, the first and the last ControlID.
        /// </summary>
        internal static void Cell(WindowBase cell)
        {
            if (cell == null)
            {
                return;
            }
            try
            {
                if (sCells == null)
                {
                    List<CellKind> kinds = new List<CellKind>();
                    foreach (string print in BetterBuildUiDeltaData.Cells.Keys)
                    {
                        string[] parts = print.Split(':');
                        CellKind kind = new CellKind();
                        kind.Name = print;
                        kind.Count = int.Parse(parts[0], CultureInfo.InvariantCulture);
                        kind.First = Convert.ToUInt32(parts[1], 16);
                        kind.Last = Convert.ToUInt32(parts[2], 16);
                        kind.Ops = Parsed(BetterBuildUiDeltaData.Cells, print);
                        kinds.Add(kind);
                    }
                    sCells = kinds.ToArray();
                }
                int count = 0;
                for (uint i = 0; i < 32U; i++)
                {
                    WindowBase child = cell.GetChildByIndex(i);
                    if (child == null)
                    {
                        break;
                    }
                    sChildren[count++] = child;
                }
                if (count == 0)
                {
                    return;
                }
                uint first = sChildren[0].ID, last = sChildren[count - 1].ID;
                for (int k = 0; k < sCells.Length; k++)
                {
                    CellKind kind = sCells[k];
                    if (kind.Count == count && kind.First == first && kind.Last == last)
                    {
                        CellOps(cell, kind, count);
                        break;
                    }
                }
            }
            catch (Exception bbError)
            {
                BetterBuildLog.Quiet("BetterBuildUiDelta.Cell", bbError);
            }
            finally
            {
                Array.Clear(sChildren, 0, sChildren.Length);
            }
        }

        private static void CellOps(WindowBase cell, CellKind kind, int count)
        {
            foreach (Op op in kind.Ops)
            {
                WindowBase window = cell;
                if (op.Ids.Length > 0)
                {
                    // the first step among the children already listed
                    window = null;
                    int nth = op.Nth[0];
                    for (int i = 0; i < count; i++)
                    {
                        if (sChildren[i].ID == op.Ids[0] && nth-- == 0)
                        {
                            window = sChildren[i];
                            break;
                        }
                    }
                    if (window != null && op.Ids.Length > 1)
                    {
                        window = Walk(window, op.Ids, op.Nth, 1);
                    }
                }
                if (window == null)
                {
                    Logged("cell " + kind.Name + ": not found " + op.F[1]);
                    continue;
                }
                if (op.Kind == 'A')
                {
                    window.Area = Pixels(op.Numbers);
                }
                else if (op.Kind == 'D')
                {
                    DrawableBase drawing = Drawing(window, int.Parse(op.F[2], CultureInfo.InvariantCulture));
                    if (drawing == null)
                    {
                        Logged("cell " + kind.Name + ": no drawing " + op.F[1]);
                        continue;
                    }
                    Set(DrawingHandle(drawing), Hex(op.F[3]), op.F[4], op.F[5], false);
                }
            }
        }

        // ------------------------------------------------------------ one screen

        private sealed class Run
        {
            private readonly string mKey;
            private readonly WindowBase mRoot;
            private readonly string mScreen;        // the screen (Buy, Build...), for a grid's run too
            private readonly WindowBase mScreenRoot;
            private readonly ExpandableCatalogGrid mGrid;   // a catalog grid's run: the grid
            private readonly Dictionary<string, WindowBase> mFound = new Dictionary<string, WindowBase>();
            private int mDone, mMissing, mFailed;

            internal Run(string key, WindowBase root)
                : this(key, root, null, key, root)
            {
            }

            private Run(string key, WindowBase root, ExpandableCatalogGrid grid, string screen, WindowBase screenRoot)
            {
                mKey = key;
                mRoot = root;
                mGrid = grid;
                mScreen = screen;
                mScreenRoot = screenRoot;
            }

            internal void Apply(Op[] ops)
            {
                // Every window of the game is found before anything changes (IDs change,
                // windows go, windows come before them).
                // One operation that cannot be read never stops the screen's others.
                foreach (Op op in ops)
                {
                    try
                    {
                        Find(op.F[1], op);
                        // The brothers an added window goes in front of ("*": none, it goes
                        // behind all of them: not a window to find).
                        if (op.Kind == '+' && op.F.Length > 4 && op.F[4].Length > 0 && op.F[4] != Last)
                        {
                            foreach (string token in op.F[4].Split(';'))
                            {
                                if (!token.StartsWith("+"))
                                {
                                    Find(Join(op.F[1], token), null);
                                }
                            }
                        }
                    }
                    catch (Exception)
                    {
                        mFailed++;
                    }
                }
                foreach (Op op in ops)
                {
                    try
                    {
                        One(op);
                    }
                    catch (Exception)
                    {
                        mFailed++;
                    }
                }
            }

            private void One(Op op)
            {
                string[] f = op.F;
                if (op.Kind == 'G')
                {
                    ExpandableCatalogGrid grid = Target(f[1]) as ExpandableCatalogGrid;
                    if (grid == null)
                    {
                        Missing(f[1] + " (catalog grid)");
                        return;
                    }
                    if (op.Grid == null)
                    {
                        Missing("grid " + f[2]);
                        return;
                    }
                    Run run = new Run(mKey + "/" + f[2], grid, grid, mScreen, mScreenRoot);
                    run.Apply(op.Grid);
                    // The grid's tabs show their states; without a known theme the frame's
                    // corner under the first tab is drawn square.
                    BetterBuildVisualStates.WatchCatalogGlyphs(grid, BetterBuildToolbar.OnCatalogGlyphTick);
                    Window border = BetterBuildVisualStates.CatalogCornerHost(grid);
                    if (border != null)
                    {
                        BetterBuildThemeText.TitleInk();
                        if (!BetterBuildThemeText.KnownThemed())
                        {
                            BetterBuildVisualStates.AddCatalogCorner(border, UIScale.Px(1f));
                        }
                    }
                    mDone += run.mDone;
                    mMissing += run.mMissing;
                    mFailed += run.mFailed;
                    return;
                }
                WindowBase window = Target(f[1]);
                if (window == null)
                {
                    return;
                }
                switch (op.Kind)
                {
                    case 'A':
                        window.Area = Pixels(op.Numbers);
                        break;
                    case 'P':
                        Set(BetterBuildBorrow.Handle(window), Hex(f[2]), f[3], f[4], true);
                        break;
                    case 'Q':
                        {
                            uint handle = BetterBuildBorrow.Handle(window);
                            uint propId = Hex(f[2]);
                            if (f[3].Length > 0 && Manager.GetUInt32Property(handle, propId) != Value(f[3]))
                            {
                                return;   // the theme's own colour stays
                            }
                            Manager.SetUInt32Property(handle, propId, Value(f[4]));
                            break;
                        }
                    case 'D':
                        {
                            DrawableBase drawing = Drawing(window, int.Parse(f[2], CultureInfo.InvariantCulture));
                            if (drawing == null)
                            {
                                Missing(f[1] + " (drawing " + f[2] + ")");
                                return;
                            }
                            Set(DrawingHandle(drawing), Hex(f[3]), f[4], f[5], false);
                            window.Invalidate();
                            break;
                        }
                    case 'I':
                        {
                            DrawableBase drawing = Drawing(window, int.Parse(f[2], CultureInfo.InvariantCulture));
                            int state = int.Parse(f[3], CultureInfo.InvariantCulture);
                            UIImage image = f[4].Length > 0 ? UIManager.LoadUIImage(Key(f[4])) : null;
                            IconDrawable icon = drawing as IconDrawable;
                            StdDrawable picture = drawing as StdDrawable;
                            if (state < 0 && icon != null)
                            {
                                icon.Image = image;
                            }
                            else if (state >= 0 && picture != null)
                            {
                                picture[(DrawableBase.ControlStates)state] = image;
                            }
                            else
                            {
                                Missing(f[1] + " (picture " + f[2] + "/" + f[3] + ")");
                                return;
                            }
                            window.Invalidate();
                            break;
                        }
                    case 'E':
                        {
                            ExpandableCatalogGrid grid = window as ExpandableCatalogGrid;
                            if (grid == null)
                            {
                                Missing(f[1] + " (catalog grid)");
                                return;
                            }
                            uint value = Value(f[3]);
                            switch (f[2])
                            {
                                case "VisibleColumns": grid.VisibleColumns = value; break;
                                case "VisibleRows": grid.VisibleRows = value; break;
                                case "ClosedNumRows": grid.ClosedNumRows = value; break;
                                case "MinColumnsToExpand": grid.MinColumnsToExpand = value; break;
                                default: Missing("grid property " + f[2]); return;
                            }
                            break;
                        }
                    case 'N':
                        window.ID = Hex(f[2]);
                        break;
                    case 'R':
                        {
                            WindowBase parent = window.Parent;
                            if (parent != null)
                            {
                                parent.DestroyChild(window);
                            }
                            break;
                        }
                    case '+':
                        if (!Add(window, op))
                        {
                            return;
                        }
                        break;
                    default:
                        Missing("operation " + f[0]);
                        return;
                }
                mDone++;
            }

            // Better Build's windows (one of its layouts, one or more windows side by side),
            // put under the game's window in their place among its brothers.
            private bool Add(WindowBase parent, Op op)
            {
                string[] ids = op.F[3].Split(';');
                uint[] wanted = new uint[ids.Length];
                for (int i = 0; i < ids.Length; i++)
                {
                    wanted[i] = Hex(ids[i]);
                }
                if (parent.GetChildByID(wanted[0], false) != null)
                {
                    return false;   // already there
                }
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(op.F[2], 0U));
                if (layout == null)
                {
                    Missing("layout " + op.F[2]);
                    return false;
                }
                WindowBase[] added = new WindowBase[wanted.Length];
                for (int i = 0; i < wanted.Length; i++)
                {
                    WindowBase window = layout.GetWindowByExportID(i + 1);
                    if (window == null || window.ID != wanted[i])
                    {
                        Missing("layout " + op.F[2] + " window " + ids[i]);
                        continue;
                    }
                    parent.AddChild(window);
                    added[i] = window;
                    if (mGrid != null && parent.ID == GridSubLayoutId)
                    {
                        GridWidget(window);
                    }
                    // its style (the toolbar's buttons...): on the screen's first tick
                    BetterBuildToolbar.Added(mScreen, mScreenRoot, window);
                }
                Order(parent, added, op.F[1], op.F.Length > 4 ? op.F[4] : string.Empty);
                return true;
            }

            // A window added to a catalog grid, of the IDs the grid shows only when opened
            // (or only when closed): the grid's lists, as the grid's own layout would have
            // put it there, and shown as the grid is now.
            private void GridWidget(WindowBase window)
            {
                uint id = window.ID;
                string field = id >= 0x200U && id <= 0x2FFU ? "mWidgetsShownOnOpen"
                    : id >= 0x300U && id <= 0x3FFU ? "mWidgetsShownOnClose" : null;
                if (field == null)
                {
                    return;
                }
                FieldInfo info = typeof(ExpandableCatalogGrid).GetField(field, AnyInstance);
                List<WindowBase> list = info != null ? info.GetValue(mGrid) as List<WindowBase> : null;
                if (list == null)
                {
                    Missing("catalog grid list " + field);
                    return;
                }
                list.Add(window);
                bool open = mGrid.Expanded;
                window.Visible = field == "mWidgetsShownOnOpen" ? open : !open;
            }

            // The added windows' place among their brothers, as Better Build's copy had them.
            // The game draws a window's first child in front of the next ones (a layout lists
            // a panel's background last): the brothers listed before the added windows are in
            // front of them, the others behind. "*": the added windows came last in the copy, they
            // go behind all their brothers (a card's or a panel's drawing, under the controls laid
            // on it). None listed: they came first, in front of all their brothers (the catalog's
            // "B" button, over the catalog).
            private const string Last = "*";

            private void Order(WindowBase parent, WindowBase[] added, string parentPath, string before)
            {
                if (before == Last)
                {
                    for (int i = 0; i < added.Length; i++)
                    {
                        if (added[i] != null)
                        {
                            added[i].MoveToBack();
                        }
                    }
                    return;
                }
                for (int i = added.Length - 1; i >= 0; i--)
                {
                    if (added[i] != null)
                    {
                        added[i].MoveToFront();
                    }
                }
                if (string.IsNullOrEmpty(before))
                {
                    return;
                }
                string[] tokens = before.Split(';');
                for (int i = tokens.Length - 1; i >= 0; i--)
                {
                    WindowBase brother;
                    if (tokens[i].StartsWith("+"))
                    {
                        string token = tokens[i].Substring(1);
                        brother = parent.GetChildByID(Hex(token.Substring(0, token.IndexOf('#'))), false);
                    }
                    else
                    {
                        mFound.TryGetValue(Join(parentPath, tokens[i]), out brother);
                    }
                    if (brother != null && brother.Parent == parent)
                    {
                        brother.MoveToFront();
                    }
                }
            }

            private void Find(string path, Op op)
            {
                if (mFound.ContainsKey(path))
                {
                    return;
                }
                if (path.Length == 0)
                {
                    mFound[path] = mRoot;
                    return;
                }
                uint[] ids;
                int[] nth;
                if (op != null)
                {
                    ids = op.Ids;
                    nth = op.Nth;
                }
                else
                {
                    ParsePath(path, out ids, out nth);
                }
                mFound[path] = Walk(mRoot, ids, nth, 0);
            }

            private WindowBase Target(string path)
            {
                WindowBase window;
                mFound.TryGetValue(path, out window);
                if (window == null)
                {
                    Missing(path);
                }
                return window;
            }

            private void Missing(string what)
            {
                mMissing++;
            }

            internal void Report()
            {
                if (mMissing > 0 || mFailed > 0)
                {
                    Logged("UI delta " + mKey + ": " + mDone + " done, " + mMissing + " not found, " + mFailed + " failed");
                }
            }
        }

        // ------------------------------------------------------------ the report

        private static readonly List<string> sNoted = new List<string>();

        /// <summary>A problem met elsewhere for Better Build's added windows (the toolbar), for the
        /// log: noted once.</summary>
        internal static void Problem(string text)
        {
            Logged(text);
        }

        // A screen that got less than it should, or a problem: one line in the error log
        // (written only if the mod really fails), each text once, at most 50.
        private static void Logged(string text)
        {
            if (sNoted.Contains(text) || sNoted.Count > 50)
            {
                return;
            }
            sNoted.Add(text);
            BetterBuildLog.Info(text);
        }

        // ------------------------------------------------------------ windows and values

        // "id#n" step by step: the n-th child with that ControlID.
        private static WindowBase Walk(WindowBase from, uint[] ids, int[] nth, int start)
        {
            WindowBase window = from;
            for (int step = start; step < ids.Length && window != null; step++)
            {
                int left = nth[step];
                WindowBase found = null;
                for (uint i = 0; i < 1024U; i++)
                {
                    WindowBase child = window.GetChildByIndex(i);
                    if (child == null)
                    {
                        break;
                    }
                    if (child.ID == ids[step] && left-- == 0)
                    {
                        found = child;
                        break;
                    }
                }
                window = found;
            }
            return window;
        }

        private static string Join(string parent, string token)
        {
            return parent.Length == 0 ? token : parent + "/" + token;
        }

        private static MethodInfo sDrawingGetter;
        private static bool sDrawingGetterTried;

        // The window's drawing, or a part of it (index: part of a multi-drawing, -1 itself).
        private static DrawableBase Drawing(WindowBase window, int index)
        {
            DrawableBase drawing = null;
            Button button = window as Button;
            Window plain = window as Window;
            if (button != null)
            {
                drawing = button.Drawable;
            }
            else if (plain != null)
            {
                drawing = plain.Drawable;
            }
            else
            {
                if (!sDrawingGetterTried)
                {
                    sDrawingGetterTried = true;
                    sDrawingGetter = typeof(UIManager).GetMethod("GetDrawableProperty", AnyStatic, null,
                        new Type[] { typeof(uint), typeof(uint), typeof(uint) }, null);
                }
                if (sDrawingGetter != null)
                {
                    drawing = sDrawingGetter.Invoke(null, new object[] { BetterBuildBorrow.Handle(window), DrawingProperty, 0U }) as DrawableBase;
                }
            }
            if (index < 0 || drawing == null)
            {
                return drawing;
            }
            MultiDrawable parts = drawing as MultiDrawable;
            return parts != null ? parts[(uint)index] : null;
        }

        private static readonly FieldInfo DrawingHandleField =
            typeof(DrawableBase).GetField("mDrawableHandle", AnyInstance);

        private static uint DrawingHandle(DrawableBase drawing)
        {
            object value = DrawingHandleField != null ? DrawingHandleField.GetValue(drawing) : null;
            return value is uint ? (uint)value : 0U;
        }

        private static IUIManager sManager;

        // The game's UI manager (as UIManager gets it).
        private static IUIManager Manager
        {
            get
            {
                if (sManager == null)
                {
                    sManager = AppDomain.CurrentDomain.GetData("UIManager") as IUIManager;
                    if (sManager == null)
                    {
                        FieldInfo field = typeof(UIManager).GetField("gUIMgr", AnyStatic);
                        sManager = field != null ? field.GetValue(null) as IUIManager : null;
                    }
                }
                return sManager;
            }
        }

        private static void Set(uint handle, uint propId, string type, string value, bool pixels)
        {
            if (handle == 0U)
            {
                throw new InvalidOperationException("no handle");
            }
            switch (type)
            {
                case "u":
                    Manager.SetUInt32Property(handle, propId, Value(value));
                    break;
                case "f":
                    Manager.SetFloatProperty(handle, propId, float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture));
                    break;
                case "r":
                    {
                        float[] v = Floats(value);
                        Manager.SetRectFloatProperty(handle, propId, pixels ? Pixels(v) : new Rect(v[0], v[1], v[2], v[3]));
                        break;
                    }
                case "v":
                    {
                        float[] v = Floats(value);
                        Manager.SetVector2FloatProperty(handle, propId, pixels ? new Vector2(UIScale.Px(v[0]), UIScale.Px(v[1])) : new Vector2(v[0], v[1]));
                        break;
                    }
                case "t":
                    Manager.SetStringProperty(handle, propId, Responder.Instance.LocalizationModel.LocalizeString(value));
                    break;
                case "s":
                    Manager.SetStringProperty(handle, propId, value);
                    break;
                default:
                    throw new InvalidOperationException("value type " + type);
            }
        }

        private static Rect Pixels(float[] v)
        {
            return new Rect(UIScale.Px(v[0]), UIScale.Px(v[1]), UIScale.Px(v[2]), UIScale.Px(v[3]));
        }

        private static float[] Floats(string text)
        {
            string[] parts = text.Split(',');
            float[] values = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                values[i] = float.Parse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            return values;
        }

        // A ControlID or property ID: hex, with or without 0x.
        private static uint Hex(string text)
        {
            text = text.Trim();
            if (text.StartsWith("0x") || text.StartsWith("0X"))
            {
                text = text.Substring(2);
            }
            return text.Length > 0 ? Convert.ToUInt32(text, 16) : 0U;
        }

        // A property value: 0x... hex, otherwise decimal.
        private static uint Value(string text)
        {
            text = text.Trim();
            if (text.StartsWith("0x") || text.StartsWith("0X"))
            {
                return Convert.ToUInt32(text.Substring(2), 16);
            }
            return text.StartsWith("-")
                ? unchecked((uint)int.Parse(text, CultureInfo.InvariantCulture))
                : Convert.ToUInt32(text, CultureInfo.InvariantCulture);
        }

        // "2f7d0004:00000000:df2c9ae8aecabbe0" (type:group:instance)
        private static ResourceKey Key(string text)
        {
            string[] parts = text.Split(':');
            return new ResourceKey(Convert.ToUInt64(parts[2], 16), Convert.ToUInt32(parts[0], 16), Convert.ToUInt32(parts[1], 16));
        }
    }
}
