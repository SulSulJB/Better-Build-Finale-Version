// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
namespace Sims3.BetterBuildPlacement;
// A wall object hung low, held by an unseen support of its own (PlacementTools, WallSupports).
// Not the resize support: a class, a list and a worker of their own; only the way the unseen
// model is made and its private slot are the same.
public class WallLightSupport : GameObject
{
	public GameObject wallTarget;
	// How far the support stands above the object (a save holds no support: see WallSupports).
	public float wallLift;
	[Persistable(false)] public Matrix44 wallVisible;
	[Persistable(false)] public Sims3.SimIFace.CAS.SimBuilder wallBuilder;
	[Persistable(false)] public StateMachineClient wallClient;
	[Persistable(false)] public bool wallReady;
	// The object's model is hidden by the module: its floor is above the one shown.
	[Persistable(false)] public bool wallLevelHidden;
	public override bool HandToolAllowPlacementInSlot(IGameObject child, Slot slot, AdditionalSlotPlacementCheckResults checks)
	{
		checks.CacheResult = false;
		if (child != wallTarget || !PlacementTools.Alive(wallTarget) || (uint)slot != PlacementTools.ContinuousScaleSlot) return false;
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
		return PlacementTools.Alive(wallTarget) ? wallTarget.Copy(movingOut) : null;
	}
	// The game destroys an object with whatever stands in its slots: the player's object is
	// let go first.
	public override void Destroy()
	{
		try { PlacementTools.BeforeWallSupportDestroyed(this); }
		catch (ResetException) { throw; }
		catch (Exception) { }
		base.Destroy();
	}
}
