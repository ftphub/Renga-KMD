using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace RengaKMD.Lab;
internal sealed partial class ModelNodesCore
{
    internal string TestLegacyMigration(Guid id,Action? migrate=null){var p=native.Project();var g=GetGroup(id);var all=Objects(p);var original=JsonSerializer.Serialize(g);Item Legacy(Item a)=>a with{Level=a.Level+123,LevelGuid=null};var legacy=g with{Hosts=g.Hosts.Select(Legacy).ToList(),Parts=g.Parts.Select(Legacy).ToList()};var text=JsonSerializer.Serialize(legacy);var before=NativeCore.Snapshot(p.Model);NativeCore.Tx(p,()=>{foreach(var part in g.Parts)all[part.Id].GetProperties().Get(GroupProperty).SetStringValue(text);},p.Model);try{NativeCore.Need(Inventory().Single(x=>x.Id==id).Status=="REVIEW","Старая запись должна требовать подтверждения");if(migrate==null)MigrateLegacy(id);else migrate();var fresh=GetGroup(id);NativeCore.Need(fresh.Hosts.Concat(fresh.Parts).All(i=>i.LevelGuid.HasValue&&i.LevelGuid!=Guid.Empty),"GUID уровня не сохранён");NativeCore.Need(Inventory().Single(x=>x.Id==id).Status=="OK","Миграция не подтверждена");var after=NativeCore.Snapshot(p.Model);NativeCore.Need(before.Count==after.Count&&before.All(x=>after.TryGetValue(x.Key,out var v)&&v==x.Value),"Миграция изменила объекты");return "Миграция старой записи с изменённым ID: REVIEW → OK; GUID компонентов неизменны.";}catch{NativeCore.Tx(p,()=>{foreach(var part in g.Parts)all[part.Id].GetProperties().Get(GroupProperty).SetStringValue(original);},p.Model);throw;}}
}
internal sealed partial class FullLab
{
    private void Run100(){
        Test("Совместимость стиля: пластина 44×44 вместо 400×400, отказ до создания",()=>{var snap=NativeCore.Snapshot(m);int id=NativeCore.Style(p,p.PlateStyles,Renga.EntityTypes.PlateStyle,NativeCore.Rectangle,tag+"-small-style",NativeCore.ShapeValues(NativeCore.Rectangle,44,44));var e=p.PlateStyles.GetById(id);int styles=p.PlateStyles.GetIds().Cast<int>().Count();bool mismatch=false;try{NativeCore.ValidatePlateStyle(p,e.UniqueId,400,400,false);}catch(NativeCore.PlateStyleMismatch ex){mismatch=ex.Message.Contains("44")&&ex.Message.Contains("400")&&BetaWindow.IsUserNotice(ex);}Need(mismatch,"Несовместимый размер не отклонён");NativeCore.ValidatePlateStyle(p,e.UniqueId,44,44,false);Need(p.PlateStyles.GetIds().Cast<int>().Count()==styles&&NativeCore.Snapshot(m).OrderBy(a=>a.Key).SequenceEqual(snap.OrderBy(a=>a.Key)),"Проверка стиля изменила проект");return "Известный стиль: несовместимый габарит отклонён до построения; совпадающий разрешён; тип предупреждения проверен.";});
        Test("Устойчивый идентификатор уровня: регрессия и совместимость JSON",()=>ModelNodesCore.LevelRegression());
        Test("БК-04 с треугольными рёбрами и миграция старой записи уровня",()=>{Require(stdl!=null,"Нет STDL");var core=new ModelNodesCore(app,stdl!);var before=NativeCore.Snapshot(m);var o=ModelNodesCore.Default(ModelNodesCore.Kinds[2]) with{Diameter=24,Length=300,TriangularRibs=false};var g=core.InsertBase(o,Shift(At(32000,63000,0)),1100);Need(g.Parts.Count==7&&g.Parts.Count(i=>i.Role.StartsWith("Ребро"))==2,"Не полный состав треугольной базы");var after=NativeCore.Snapshot(m);Need(after.Count==before.Count+8&&before.All(x=>after.TryGetValue(x.Key,out var v)&&v==x.Value),"Неверный состав демонстрационного узла");var migrated=core.TestLegacyMigration(g.Id);var replacement=core.ReplaceTypical(g.Id,o with{TriangularRibs=true});var final=NativeCore.Snapshot(m);Need(final.Count==after.Count&&g.Parts.All(i=>!final.ContainsKey(i.Id))&&g.Hosts.All(i=>final.ContainsKey(i.Id))&&replacement.Parts.Count==7&&core.Inventory().Any(r=>r.Id==replacement.Id&&r.Status=="OK"),"Перестройка STDL-базы не подтверждена");return migrated+" Перестройка STDL-базы: исходная колонна сохранена.";});
    }
}
internal sealed partial class BetaWindow
{
    private static void CaptureAuditPage(FrameworkElement element,string path,Size size){Directory.CreateDirectory(Path.GetDirectoryName(path)!);int width=(int)size.Width,height=(int)size.Height;var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(element);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var fs=new FileStream(path,FileMode.CreateNew);encoder.Save(fs);}
}
