// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Objects.Environment;
using Sims3.SimIFace;

namespace Sims3.BetterBuildPlacement;

public partial class PlacementTools
{
	private static Dictionary<ResourceKey, Vector3[]> scaledMeshCache = new Dictionary<ResourceKey, Vector3[]>();
	private static Dictionary<ResourceKey, BoundingBox> scaledMeshBounds = new Dictionary<ResourceKey, BoundingBox>();
	private static Dictionary<ResourceKey, string> scaledMeshStatus = new Dictionary<ResourceKey, string>();
	private static int scaledMeshVertexCount;

	private static void ClearScaledMeshCache()
	{
		scaledMeshCache.Clear(); scaledMeshBounds.Clear(); scaledMeshStatus.Clear(); scaledMeshVertexCount = 0;
	}

	private static Vector3[] RejectScaledMesh(ResourceKey key, string reason)
	{
		scaledMeshStatus[key] = reason;
		return null;
	}

	private static ResourceKey ScaledMeshKey(GameObject obj)
	{
		MagicGnomeBase gnome = obj as MagicGnomeBase;
		if (gnome != null && !string.IsNullOrEmpty(gnome.mCurrentModelName))
			return new ResourceKey(ResourceUtils.HashString64("deco.pick." + gnome.mCurrentModelName.ToLowerInvariant()), 0x0333406Cu, 0xDEC034FFu);
		ResourceKey model = obj.CatalogModelKey;
		return new ResourceKey(model.InstanceId, 0x0333406Cu, model.GroupId ^ 0xDEC03400u);
	}

	private static Vector3 ReadMeshVector(byte[] data, int offset)
	{
		return new Vector3(BitConverter.ToSingle(data, offset), BitConverter.ToSingle(data, offset + 4), BitConverter.ToSingle(data, offset + 8));
	}

	private static string TrimMeshXml(string xml)
	{
		// Avoid a constant char[] initializer: Roslyn would emit extra IL types
		// for its backing blob, unlike the original assembly's 49-type contract.
		int first = 0, last = xml.Length;
		while (first < last && (xml[first] == '\uFEFF' || xml[first] == '\0' || char.IsWhiteSpace(xml[first]))) first++;
		while (last > first && (xml[last - 1] == '\uFEFF' || xml[last - 1] == '\0' || char.IsWhiteSpace(xml[last - 1]))) last--;
		return xml.Substring(first, last - first);
	}

	private static Vector3[] GetScaledMesh(GameObject obj, BoundingBox bounds)
	{
		ResourceKey key = ScaledMeshKey(obj);
		Vector3[] mesh;
		if (!scaledMeshCache.TryGetValue(key, out mesh))
		{
			if (scaledMeshCache.Count >= 256) ClearScaledMeshCache();
			scaledMeshCache[key] = null; // A missing/unsupported model is queried once.
			scaledMeshStatus[key] = "chargement";
			try
			{
				// The XML reader is the authority. A separate resource-existence
				// preflight must not suppress a resource this reader can open.
				string xml = Simulator.LoadXMLString(key);
				if (string.IsNullOrEmpty(xml)) return RejectScaledMesh(key, "XML absent ou illisible");
				System.Xml.XmlDocument document = new System.Xml.XmlDocument();
				document.LoadXml(TrimMeshXml(xml));
				if (document.DocumentElement == null || document.DocumentElement.Name != "mesh")
					return RejectScaledMesh(key, "racine XML incorrecte");
				byte[] data = Convert.FromBase64String(document.DocumentElement.InnerText);
				if (data.Length < 32) return RejectScaledMesh(key, "entete trop court");
				uint nv = BitConverter.ToUInt32(data, 0), ni = BitConverter.ToUInt32(data, 4);
				if (nv == 0 || nv > 100000 || ni == 0 || ni > 300000 || ni % 3 != 0 || data.Length != 32 + 12 * nv + 4 * ni)
					return RejectScaledMesh(key, "longueur/compteurs invalides");
				// TS3 is a 32-bit process. Bound retained triangle storage to about
				// 18 MB even when many complex objects have been resized.
				if (scaledMeshVertexCount + ni > 1500000)
				{
					ClearScaledMeshCache();
					scaledMeshCache[key] = null;
				}
				BoundingBox modelBounds = new BoundingBox();
				modelBounds.min = ReadMeshVector(data, 8); modelBounds.max = ReadMeshVector(data, 20);
				mesh = new Vector3[ni];
				for (int i = 0; i < mesh.Length; i++)
				{
					uint vertex = BitConverter.ToUInt32(data, 32 + (int)nv * 12 + i * 4);
					if (vertex >= nv) return RejectScaledMesh(key, "indice hors sommets");
					mesh[i] = ReadMeshVector(data, 32 + (int)vertex * 12);
					if (!PickFinite(mesh[i].x) || !PickFinite(mesh[i].y) || !PickFinite(mesh[i].z))
						return RejectScaledMesh(key, "sommet non fini");
				}
				scaledMeshBounds[key] = modelBounds;
				scaledMeshCache[key] = mesh;
				scaledMeshVertexCount += mesh.Length;
			}
			catch (ResetException) { throw; }
			catch (Exception ex)
			{
				Log("TAILLE forme indisponible: " + ex.GetType().Name + " " + ex.Message);
				return RejectScaledMesh(key, ex.GetType().Name + ": " + ex.Message);
			}
		}
		if (mesh == null) return null;
		// A changed model/pose must not reuse a mismatching catalog silhouette.
		BoundingBox known = scaledMeshBounds[key];
		Vector3 low = known.min - bounds.min, high = known.max - bounds.max;
		if (Math.Abs(low.x) > .003f || Math.Abs(low.y) > .003f || Math.Abs(low.z) > .003f
			|| Math.Abs(high.x) > .003f || Math.Abs(high.y) > .003f || Math.Abs(high.z) > .003f)
			return RejectScaledMesh(key, "bounds differents");
		scaledMeshStatus[key] = "charge";
		return mesh;
	}

	private static bool HitPickTriangles(Vector3[] triangles, Matrix44 pose, float size, Vector3 origin, Vector3 direction, out float distance)
	{
		distance = float.MaxValue;
		Vector3 relative = origin - new Vector3(pose.pos.x, pose.pos.y, pose.pos.z);
		Vector3 right = new Vector3(pose.right.x, pose.right.y, pose.right.z);
		Vector3 up = new Vector3(pose.up.x, pose.up.y, pose.up.z);
		Vector3 at = new Vector3(pose.at.x, pose.at.y, pose.at.z);
		Vector3 o = new Vector3(PickDot(relative, right), PickDot(relative, up), PickDot(relative, at)) * (1f / size);
		Vector3 d = new Vector3(PickDot(direction, right), PickDot(direction, up), PickDot(direction, at)) * (1f / size);
		for (int i = 0; i < triangles.Length; i += 3)
		{
			Vector3 edge1 = triangles[i + 1] - triangles[i], edge2 = triangles[i + 2] - triangles[i];
			Vector3 p = PickCross(d, edge2);
			float det = PickDot(edge1, p);
			if (Math.Abs(det) < 1e-12f) continue;
			float inverse = 1f / det;
			Vector3 t = o - triangles[i];
			float u = PickDot(t, p) * inverse;
			if (u < 0f || u > 1f) continue;
			Vector3 q = PickCross(t, edge1);
			float v = PickDot(d, q) * inverse;
			if (v < 0f || u + v > 1f) continue;
			float hit = PickDot(edge2, q) * inverse;
			if (hit >= 0f && hit < distance && PickFinite(hit)) distance = hit;
		}
		return distance < float.MaxValue;
	}

	public static bool AllowApproximateBoundsPicking = false;

    private static bool CanRefineScaledPick(GameObject obj)
    {
        return AllowApproximateBoundsPicking || GetScaledMesh(obj, Objects.GetBoundingBox(obj.ObjectId)) != null;
    }

	private static bool HitScaledObject(GameObject obj, float size, Vector3 origin, Vector3 direction, out float distance)
	{
		Matrix44 pose = GetDecoTransform(obj.ObjectId);
		BoundingBox bounds = Objects.GetBoundingBox(obj.ObjectId);
		if (!HitScaledBounds(pose, bounds, size, origin, direction, out distance)) return false;
		Vector3[] mesh = GetScaledMesh(obj, bounds);
		return mesh == null ? AllowApproximateBoundsPicking : HitPickTriangles(mesh, pose, size, origin, direction, out distance);
	}
}
