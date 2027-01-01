// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

// The game saves the static fields marked [PersistableStatic] only in the assemblies that
// carry this mark (SimIFace, PersistStatic.GameplayInitialize): the module's list of resized
// objects' sizes (ContinuousSave.cs) is one.
using Sims3.SimIFace;

[assembly: PersistableStatic]
