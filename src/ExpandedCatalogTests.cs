using System.IO;
using System.Text.Json;
using Renga;

namespace RengaKMD.Lab;
internal sealed partial class FullLab
{
    private void Run110()
    {
        List<ModelNodesCore.CatalogEntry>? entries=null;
        Test("Расширенный каталог: 58 схем, уникальность кодов и формулы",()=>{entries=ModelNodesCore.LoadExpandedCatalog(pluginFolder);Need(entries.Count==58,"Каталог неполон");return "58 параметрических схем; "+entries.Select(e=>e.Category).Distinct().Count()+" семейств.";});
        for(int k=0;k<58;k++){
            int index=k;var entry=entries!=null&&index<entries.Count?entries[index]:null;
            Test("Расширенная библиотека: "+(entry?.Display??("позиция "+(index+1))),()=>{
                Require(entry!=null&&stdl!=null,"Каталог или STDL не загружен");var e=entry!;var core=new ModelNodesCore(app,stdl!);var pars=ModelNodesCore.CatalogDefaults(e);var recipe=core.BuildCatalog(e,pars,20,ModelNodesCore.Anchors[0]);var point=Shift(At(2000+(index%8)*4000,112000+(index/8)*5000,0));var original=NativeCore.Snapshot(m);
                var invalid=new Dictionary<string,double>(pars);var first=e.Parameters.First();invalid[first.Key]=first.Min-1;bool rejected=false;try{core.BuildCatalog(e,invalid,20,ModelNodesCore.Anchors[0]);}catch(InvalidOperationException){rejected=true;}Need(rejected,"Некорректный параметр принят");
                var adjusted=new Dictionary<string,double>(pars);adjusted[first.Key]=Math.Min(first.Max,first.Default+5);var other=core.BuildCatalog(e,adjusted,20,ModelNodesCore.Anchors[0]);Need(other.Parts.Count==recipe.Parts.Count&&JsonSerializer.Serialize(other)!=JsonSerializer.Serialize(recipe),"Изменение размеров не применено / изменило состав");if(e.HasFasteners){var without=core.BuildCatalog(e,pars,20,ModelNodesCore.Anchors[0],includeFasteners:false);Need(without.Parts.Count<recipe.Parts.Count,"Отключение крепежа не применено");}
                var path=Path.Combine(dir,"catalog-110",e.Code+".node.json");ModelNodesCore.SaveCustom(path,recipe);var loaded=ModelNodesCore.LoadCustom(path);Need(JsonSerializer.Serialize(loaded)==JsonSerializer.Serialize(recipe),"Шаблон не сохраняет параметры");
                var scene=core.SceneCustom(recipe,point);Need(scene.Count==recipe.Parts.Count,"Предпросмотр неполон");Need(NativeCore.Snapshot(m).OrderBy(x=>x.Key).SequenceEqual(original.OrderBy(x=>x.Key)),"Предпросмотр изменил модель");var g=core.CreateCustom(recipe,point);var now=NativeCore.Snapshot(m);Need(g.Parts.Count==recipe.Parts.Count&&now.Count==original.Count+recipe.Parts.Count&&original.All(x=>now.TryGetValue(x.Key,out var typ)&&typ==x.Value),"Состав / сохранность исходных объектов");
                for(int i=0;i<g.Parts.Count;i++){if(recipe.Parts[i].Kind==ModelNodesCore.PartKinds[0]||recipe.Parts[i].Template==FastenerCore.PlateKey)Need(g.Parts[i].Box.Near(scene[i].Bounds),"Фактические габариты не совпадают с предпросмотром");var expected=recipe.Parts[i].Kind==ModelNodesCore.PartKinds[5]?EntityTypes.Equipment:EntityTypes.Plate;Need(g.Parts[i].Type==expected&&g.Parts[i].Role==recipe.Parts[i].Name,"Не совпадает тип / роль компонента");Need(g.Parts[i].Box.X1>g.Parts[i].Box.X0&&g.Parts[i].Box.Y1>g.Parts[i].Box.Y0&&g.Parts[i].Box.Z1>g.Parts[i].Box.Z0,"Нет трёхмерных габаритов");}
                Need(core.Inventory().Any(r=>r.Id==g.Id&&r.Status=="OK"),"Созданный узел не актуален");bool duplicate=false;try{core.CreateCustom(recipe,point);}catch(InvalidOperationException){duplicate=true;}Need(duplicate&&now.OrderBy(x=>x.Key).SequenceEqual(NativeCore.Snapshot(m).OrderBy(x=>x.Key)),"Повторная вставка не заблокирована");File.WriteAllText(Path.Combine(dir,"catalog-110",e.Code+".result.json"),JsonSerializer.Serialize(g,new JsonSerializerOptions{WriteIndented=true}));return $"{e.Code}: {g.Parts.Count} компонентов; размеры изменены, недопустимый ввод отклонён, JSON и GUID проверены, повторная вставка отклонена.";
            });
        }
    }
}
