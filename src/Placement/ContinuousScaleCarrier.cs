// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
namespace Sims3.BetterBuildPlacement;
// New integration carrier: no original discrete scaling slots or interactions.
public class ContinuousScaleCarrier : GameObject
{
    public bool continuousCarrier;
    public GameObject continuousTarget;
    public float continuousSize = 1f;
    public Vector3 continuousOffset;
    public GameObject continuousSurface;
    public Slot continuousSurfaceSlot;
    public bool continuousSurfaceBone;
    // The target's model is hidden by the module: its floor is above the one shown.
    public bool continuousLevelHidden;
    // The size the module wanted kept when the last save was written (0: none written).
    public float continuousSavedSize;
    // (Since Better Build RC35 a save holds supports with nothing on them: the module takes
    // every object off its support while the game writes a save. Supports found in a save
    // are removed at loading and new ones made; their fields are read for older saves.)
    [Persistable(false)] public Sims3.SimIFace.CAS.SimBuilder continuousBuilder;
    [Persistable(false)] public StateMachineClient continuousClient;
    [Persistable(false)] public bool continuousReady;
    [Persistable(false)] public float continuousRequestedSize;
    public override bool HandToolAllowPlacementInSlot(IGameObject child, Slot slot, AdditionalSlotPlacementCheckResults checks)
    {
        checks.CacheResult = false;
        if (child != continuousTarget || !PlacementTools.Alive(continuousTarget) || (uint)slot != PlacementTools.ContinuousScaleSlot) return false;
        checks.IgnoreSlotPlacementFlags = true;
        return true;
    }
    // Never in a lot written out of the world (saved to the Library, exported, moved): the
    // game leaves out an object that says no. (Its object is taken off it first: SaveGuard.)
    public override bool ExportContent(Sims3.SimIFace.CustomContent.ResKeyTable resKeyTable, Sims3.SimIFace.CustomContent.ObjectIdTable objIdTable, IPropertyStreamWriter writer)
    {
        return false;
    }
    public override IGameObject Copy(bool movingOut)
    {
        return PlacementTools.Alive(continuousTarget) ? continuousTarget.Copy(movingOut) : null;
    }
    // The game destroys an object with whatever stands in its slots: the player's object is
    // let go first (PlacementTools.BeforeContinuousCarrierDestroyed).
    public override void Destroy()
    {
        try { PlacementTools.BeforeContinuousCarrierDestroyed(this); }
        catch (ResetException) { throw; }
        catch (Exception) { }
        base.Destroy();
    }
    public IGameObject HandToolGetObjectForClone() { return this; }
    public IGameObject HandToolCloneObject() { return Copy(false); }
}
