using System.IO;
namespace RengaKMD.Lab;
internal static class LibraryStore
{
    internal sealed record Entry(string Name,string Path,bool BuiltIn);
    private static bool IsStep(string f)=>new[]{".step",".stp"}.Contains(Path.GetExtension(f),StringComparer.OrdinalIgnoreCase);
    internal static List<Entry> List(string fixtures,string library){var all=new List<Entry>();foreach(var folder in new[]{fixtures,library}){if(!Directory.Exists(folder))continue;bool built=folder==fixtures;foreach(var file in Directory.GetFiles(folder).Where(IsStep).OrderBy(f=>f))all.Add(new Entry((built?"[Образец] ":"[Мой] ")+Path.GetFileName(file),file,built));}return all;}
    internal static int Add(string library,IEnumerable<string> files){Directory.CreateDirectory(library);int n=0;foreach(var f in files){if(!IsStep(f))throw new InvalidOperationException("Разрешены только STEP/STP");var target=Path.Combine(library,Path.GetFileName(f));if(string.Equals(Path.GetFullPath(f),Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase))continue;if(File.Exists(target))target=Path.Combine(library,Path.GetFileNameWithoutExtension(f)+"_"+Guid.NewGuid().ToString("N")[..6]+Path.GetExtension(f));File.Copy(f,target,false);n++;}return n;}
}
