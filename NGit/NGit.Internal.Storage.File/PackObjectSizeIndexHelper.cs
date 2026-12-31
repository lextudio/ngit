namespace NGit.Internal.Storage.File;

using Sharpen;
using IProgressMonitor = NGit.IProgressMonitor;
using ObjectId = NGit.ObjectId;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>A wrapper to write the object size index for existing packs (on disk)</summary>
public class PackObjectSizeIndexHelper {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(PackObjectSizeIndexHelper));

	/// <summary>
	/// Add an object size index to all the packs without one in this object
	/// database.
	/// </summary>
	/// <param name="db">object db for packs</param>
	/// <param name="pm">
	/// progress monitor for the object listing phase (adding size to
	///            the objects in index)
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// an error reading the packs or writing the object size index
	///             file
	/// </exception>
	public static void ForAllPacks(ObjectDirectory db, IProgressMonitor pm) {
		WindowCursor wc = (WindowCursor)db.NewReader();
		foreach (Pack pack in db.Packs) {
			Log.Info("Checking " + pack.PackName);
			//$NON-NLS-1$
			if (pack.HasObjectSizeIndex()) {
				Log.Debug("    has object size index");
				//$NON-NLS-1$
				continue;
			}
			List<PackedObjectInfo> objectsInPack = GetObjectsInPack(wc, pack, pm);
			Log.Debug(Strings.Format("    index has %d objects", Integer.ValueOf(objectsInPack.Size())));
			if (objectsInPack.IsEmpty()) {
				continue;
			}
			Log.Info("    start writing object size index");
			//$NON-NLS-1$
			PackFile packFile = pack.PackFile.Create(PackExt.ObjectSizeIndex);
			long start = JavaSystem.CurrentTimeMillis();
			using (FileOutputStream @out = new FileOutputStream(packFile))
			{
				PackObjectSizeIndexWriter writer = PackObjectSizeIndexWriter.CreateWriter(@out, 0);
				writer.Write(objectsInPack);
			}
			Log.Info(Strings.Format("     done writing. Took %d ms", Long.ValueOf(JavaSystem.CurrentTimeMillis() - start)));
		}
	}

	private static List<PackedObjectInfo> GetObjectsInPack(WindowCursor wc, Pack pack, IProgressMonitor pm) {
		IPackIndex idx = pack.Index;
		IPackReverseIndex ridx = new PackReverseIndexComputed(idx);
		pm.BeginTask("Adding size to objects in index", (int)idx.GetObjectCount());
		// This is much faster in offset order
		List<PackedObjectInfo> objs = new ArrayList<PackedObjectInfo>((int)idx.GetObjectCount());
		for (int i = 0; i < idx.GetObjectCount(); i++) {
			ObjectId oid = ridx.FindObjectByPosition(i);
			PackedObjectInfo poi = new PackedObjectInfo(oid);
			long offset = idx.FindOffset(oid);
			poi.FullSize = pack.GetObjectSize(wc, offset);
			poi.SetType(pack.GetObjectType(wc, offset));
			objs.Add(poi);
			pm.Update(1);
		}
		pm.EndTask();
		return objs;
	}

	private PackObjectSizeIndexHelper() {
	}
}
