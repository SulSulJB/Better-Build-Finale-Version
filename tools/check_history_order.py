"""Checks the undo / redo order of the placement module's journal among the game's own list.

    python3 tools/check_history_order.py

The journal's rules are written here as they are in src/Placement (HandleUndoTrigger,
HandleRedoTrigger, FinalizePendingOp, OnUndoRedoChanged): an operation of the journal has
its turn when the game's list is exactly as long as when it was made. Random histories of
the game's actions and the journal's are then undone and redone at random, and every step
must be the one a single history would give. Prints the number of steps and of mismatches
(0 expected). Change the rules here with the module's.

Not covered, and not avoidable from a script: after one of the game's actions is undone,
a new operation of the journal does not empty the game's redo list.
"""
import random

class Game:
    """The module's rules."""
    def __init__(self):
        self.U, self.R = [], []          # the game's own lists
        self.undo_ops, self.redo_ops = [], []   # the journal: (name, snapAfter)
        self.n_undo = 0
        self.redo_frames = 0
        self.log = []
    def changed(self):                   # OnUndoRedoChanged
        new_undo, new_redo = len(self.U), len(self.R)
        if new_undo == 0 and new_redo == 0:
            self.undo_ops, self.redo_ops = [], []
        elif new_undo > self.n_undo and new_redo == 0:
            self.undo_ops = [o for o in self.undo_ops if o[1] <= self.n_undo]
        if new_undo > self.n_undo and self.redo_frames <= 0:
            self.redo_ops = []
        self.n_undo = new_undo
    def native(self, name):
        self.redo_frames = 0
        self.U.append(name); self.R = []
        self.changed()
    def custom(self, name):
        self.redo_frames = 0
        self.undo_ops.append((name, self.n_undo)); self.redo_ops = []
    def undo(self):
        self.redo_frames = 0
        if self.undo_ops and self.n_undo == self.undo_ops[-1][1]:
            op = self.undo_ops.pop(); self.redo_ops.append(op); return 'undo ' + op[0]
        if self.U:
            name = self.U.pop(); self.R.append(name); self.changed(); return 'undo ' + name
        return None
    def redo(self):
        self.redo_frames = 10
        if self.redo_ops and self.n_undo == self.redo_ops[-1][1]:
            op = self.redo_ops.pop(); self.undo_ops.append(op); return 'redo ' + op[0]
        if self.R:
            name = self.R.pop(); self.U.append(name); self.changed(); return 'redo ' + name
        return None

class Ideal:
    """One history for everything."""
    def __init__(self): self.U, self.R = [], []
    def do(self, name): self.U.append(name); self.R = []
    def undo(self):
        if not self.U: return None
        n = self.U.pop(); self.R.append(n); return 'undo ' + n
    def redo(self):
        if not self.R: return None
        n = self.R.pop(); self.U.append(n); return 'redo ' + n

random.seed(7)
walks = mismatches = 0
for trial in range(20000):
    g, ideal = Game(), Ideal()
    count = 0
    for _ in range(random.randint(1, 8)):          # some actions, the game's and the gizmo's
        count += 1
        if random.random() < 0.5: g.native('N%d' % count); ideal.do('N%d' % count)
        else: g.custom('C%d' % count); ideal.do('C%d' % count)
    # then only undo and redo, at random: every answer must be the ideal one
    for _ in range(random.randint(1, 30)):
        walks += 1
        if random.random() < 0.55: a, b = g.undo(), ideal.undo()
        else: a, b = g.redo(), ideal.redo()
        if a != b:
            mismatches += 1
            if mismatches <= 3: print('MISMATCH', a, b)
            break
print('undo/redo steps checked:', walks, '| mismatches:', mismatches)
