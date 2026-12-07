using Renga;
using B=RengaKMD.Lab.ConnectionCore.Bounds;

namespace RengaKMD.Lab;

internal sealed partial class ModelNodesCore
{
    internal sealed record Candidate(Guid A,Guid B,string Kind,double Gap,string Description,string First="",string Second="");
    internal sealed record BatchRow(Guid Host,Guid? Node,string Status,string Message);
    private sealed record Member(Guid Id,int Level,int Axis,Guid Type,B Bounds);
    internal static bool CanReplaceTypical(Group g)=>g.Recipe==null&&(!IsBase(g.Kind)||AutoPlate(g.Settings));
    internal Group GetGroup(Guid id){var groups=Groups(native.Project());return groups.TryGetValue(id,out var found)?found.Group:throw new InvalidOperationException("Узел не найден в текущем проекте");}
    internal static bool SingleHostKind(string kind)=>IsBase(kind)||kind==Kinds[4]||kind==Kinds[7]||kind==Kinds[8]||kind==Kinds[9];
    // Candidate detection is deliberately read-only and bounded. Does not assert constructibility.
    private static Candidate? Match(Member a,Member b,double gapTarget,double tolerance){
        if(a.Level!=b.Level)return null;
        int axis;string kind;
        if(a.Type==EntityTypes.Beam&&b.Type==EntityTypes.Beam&&a.Axis==b.Axis){axis=a.Axis;kind=Kinds[0];}
        else if(a.Type==EntityTypes.Column&&b.Type==EntityTypes.Column){axis=2;kind=Kinds[1];}
        else if(a.Type!=b.Type){axis=a.Type==EntityTypes.Beam?a.Axis:b.Axis;kind=Kinds[6];}
        else return null;
        var first=Mid(a.Bounds,axis)<=Mid(b.Bounds,axis)?a:b;var second=first.Id==a.Id?b:a;
        double gap=Lo(second.Bounds,axis)-Hi(first.Bounds,axis);if(Math.Abs(gap-gapTarget)>tolerance||gap<0)return null;
        var(u,v)=UV(axis);if(!Near(Mid(a.Bounds,u),Mid(b.Bounds,u),tolerance))return null;
        if(kind==Kinds[6]){var beam=a.Type==EntityTypes.Beam?a:b;var column=a.Type==EntityTypes.Column?a:b;if(Lo(beam.Bounds,v)<Lo(column.Bounds,v)-tolerance||Hi(beam.Bounds,v)>Hi(column.Bounds,v)+tolerance)return null;}
        else if(!Near(Mid(a.Bounds,v),Mid(b.Bounds,v),tolerance))return null;
        return new(first.Id,second.Id,kind,gap,"Кандидат по габаритам; подтвердите контакт, свободную зону и отверстия в библиотеке узлов");
    }
    internal List<Candidate> FindCandidates(bool selectedOnly,double thickness,double tolerance){
        NativeCore.Need(double.IsFinite(thickness)&&thickness>0&&thickness<=100&&double.IsFinite(tolerance)&&tolerance>=.05&&tolerance<=20,"Толщина 0–100 мм; допуск 0,05–20 мм");
        var p=native.Project();var all=Objects(p);var ids=selectedOnly?((int[])app.Selection.GetSelectedObjects()).ToHashSet():null;
        var eligible=all.Values.Where(o=>(o.ObjectType==EntityTypes.Beam||o.ObjectType==EntityTypes.Column)&&(ids==null||ids.Contains(o.Id))).ToList();
        NativeCore.Need(eligible.Count>=2&&eligible.Count<=300,"Выберите от 2 до 300 балок/колонн. Для большой модели используйте выделение.");
        var mesh=MeshIndex(p);var members=new List<Member>();foreach(var o in eligible){if(!mesh.TryGetValue(o.Id,out var b))continue;int axis;try{if(o.ObjectType==EntityTypes.Column){Column(o);axis=2;}else axis=BeamAxis(o);members.Add(new(o.UniqueId,Level(o),axis,o.ObjectType,b));}catch(InvalidOperationException){/* unsupported member */}}
        var results=new List<Candidate>();for(int i=0;i<members.Count;i++)for(int j=0;j<i;j++){var c=Match(members[j],members[i],2*thickness,tolerance);if(c!=null){results.Add(c);NativeCore.Need(results.Count<=1000,"Более 1000 кандидатов. Уменьшите область поиска.");}}
        return results.Select(c=>c with{First=MemberLabel(p,all[c.A]),Second=MemberLabel(p,all[c.B])}).OrderBy(x=>x.Kind).ThenBy(x=>Math.Abs(x.Gap-2*thickness)).ThenBy(x=>x.A).ToList();
    }
    internal void SelectCandidate(Candidate row){var p=native.Project();var all=Objects(p);NativeCore.Need(all.ContainsKey(row.A)&&all.ContainsKey(row.B),"Кандидат больше не существует в проекте. Обновите поиск.");app.Selection.SetSelectedObjects(new int[]{all[row.A].Id,all[row.B].Id});}
    internal List<BatchRow> Batch(Options o){Validate(o);NativeCore.Need(SingleHostKind(o.Kind),"Пакетный режим только для шаблонов с одной балкой или колонной");var p=native.Project();var selection=(int[])app.Selection.GetSelectedObjects();var ids=selection.Distinct().ToArray();NativeCore.Need(ids.Length is >=1 and <=50,"Выберите 1–50 конструкций");var hosts=ids.Select(i=>Read(p,i)).Select(h=>(h.Id,h.UniqueId)).ToList();var result=new List<BatchRow>();
        try{foreach(var h in hosts){try{app.Selection.SetSelectedObjects(new int[]{h.Id});NativeCore.Need(((int[])app.Selection.GetSelectedObjects()).SequenceEqual(new[]{h.Id}),"Не удалось выделить исходную конструкцию");NativeCore.Need(Read(p,h.Id).UniqueId==h.UniqueId,"Исходный объект изменился");var g=Create(o);result.Add(new(h.UniqueId,g.Id,"OK",g.Parts.Count+" деталей"));}catch(NativeCore.RollbackFailure){throw;}catch(InvalidOperationException ex){result.Add(new(h.UniqueId,null,"REJECTED",ex.Message));}catch(Exception ex){Plugin.Log(ex);result.Add(new(h.UniqueId,null,"ERROR",ex.Message));break;}}return result;}finally{try{app.Selection.SetSelectedObjects(selection);}catch(Exception ex){Plugin.Log(ex);}}
    }
    internal static string CandidateRegression(){var a=new Member(Guid.NewGuid(),1,0,EntityTypes.Beam,new(0,-80,0,600,80,160));var b=new Member(Guid.NewGuid(),1,0,EntityTypes.Beam,new(640,-80,0,1240,80,160));NativeCore.Need(Match(a,b,40,.2)?.Kind==Kinds[0],"Не найден стык балок");NativeCore.Need(Match(a,b with{Level=2},40,.2)==null,"Разные уровни");NativeCore.Need(Match(a,b with{Bounds=new B(630,-80,0,1230,80,160)},40,.2)==null,"Неверный зазор");NativeCore.Need(Match(a,b with{Bounds=new B(640,-70,0,1240,90,160)},40,.2)==null,"Смещённая балка");var col=new Member(Guid.NewGuid(),1,2,EntityTypes.Column,new(-240,-100,-300,-40,100,500));NativeCore.Need(Match(col,a,40,.2)?.Kind==Kinds[6],"Нет пары балка–колонна");NativeCore.Need(!SingleHostKind(Kinds[6])&&SingleHostKind(Kinds[9]),"Проверка пакетного режима");return "Параллельные балки, балка–колонна, отрицательные случаи уровня, смещения и зазора";}
    private (Group Group,List<(int Id,Guid Guid)> Parts) ReplacementSource(IProject p,Guid id){var groups=Groups(p);NativeCore.Need(groups.TryGetValue(id,out var rec),"Узел не найден");var objects=Objects(p);var g=rec.Group;NativeCore.Need(g.Recipe!=null||CanReplaceTypical(g),"Для базы со штатной пластиной используйте удаление и новое создание");
        NativeCore.Need(!groups.Values.Any(x=>x.Group.Id!=id&&x.Group.Hosts.Any(h=>g.Parts.Any(i=>i.Id==h.Id))),"Детали используются как основания другого узла");
        NativeCore.Need(g.Hosts.All(h=>objects.ContainsKey(h.Id)),"Исходная конструкция удалена");var mesh=MeshIndex(p);NativeCore.Need(g.Parts.All(i=>objects.TryGetValue(i.Id,out var o)&&ReadGroup(o)==rec.Json&&mesh.TryGetValue(o.Id,out var b)&&Same(i,Capture(p,o,i.Role,b))),"Старые детали изменены или отсутствуют. Перестройка отклонена; используйте ручное редактирование.");return(g,g.Parts.Select(i=>(objects[i.Id].Id,i.Id)).ToList());}
    internal void SelectHosts(Guid id){var p=native.Project();var group=GetGroup(id);var all=Objects(p);NativeCore.Need(group.Hosts.All(x=>all.ContainsKey(x.Id)),"Исходный объект отсутствует");app.Selection.SetSelectedObjects(group.Hosts.Select(x=>all[x.Id].Id).ToArray());}
    private T WithGroupReplacement<T>(Guid id,Func<IProject,Group,HashSet<int>,T> command){var p=native.Project();var src=ReplacementSource(p,id);var previous=(int[])app.Selection.GetSelectedObjects();try{SelectHosts(id);return command(p,src.Group,src.Parts.Select(x=>x.Id).ToHashSet());}finally{try{var live=p.Model.GetObjects().GetIds().Cast<int>().ToHashSet();app.Selection.SetSelectedObjects(previous.Where(live.Contains).ToArray());}catch(Exception ex){Plugin.Log(ex);}}}
    private T WithReplacement<T>(Guid id,CustomRecipe recipe,Placement3D point,Func<IProject,Group,HashSet<int>,T> command)=>WithGroupReplacement(id,(p,g,excluded)=>{NativeCore.Need(g.Recipe!=null&&g.Recipe.Anchor==recipe.Anchor,"При перестройке нельзя менять тип привязки. Для другой привязки создайте новый узел.");return command(p,g,excluded);});
    private T WithTypical<T>(Guid id,Options o,Func<IProject,Group,HashSet<int>,T> command)=>WithGroupReplacement(id,(p,g,excluded)=>{NativeCore.Need(CanReplaceTypical(g)&&g.Kind==o.Kind&&(!IsBase(o.Kind)||AutoPlate(o)),"Выберите тот же типовой шаблон; для перестройки базы требуется автоматическая STDL-пластина");return command(p,g,excluded);});
    internal string PreviewTypicalReplacement(Guid id,Options o)=>WithTypical(id,o,(p,g,excluded)=>Prepare(o,excluded).Description+"\nСтарые детали будут заменены только после успешного создания новых.");
    internal List<SceneBox> SceneTypicalReplacement(Guid id,Options o)=>WithTypical(id,o,(p,g,excluded)=>SceneInternal(o,excluded));
    internal Group ReplaceTypical(Guid id,Options o)=>WithTypical(id,o,(p,g,excluded)=>CommitReplacement(p,g,CreateInternal(o,excluded)));
    internal string PreviewReplacement(Guid id,CustomRecipe r,Placement3D point)=>WithReplacement(id,r,point,(p,g,excluded)=>PrepareCustom(r,point,id,excluded).Note+"\nСтарые детали будут заменены только после успешного создания новых.");
    internal List<SceneBox> SceneReplacement(Guid id,CustomRecipe r,Placement3D point)=>WithReplacement(id,r,point,(p,g,excluded)=>{var plan=PrepareCustom(r,point,id,excluded);return plan.Hosts.Select(h=>new SceneBox(ConnectionCore.MeshBounds(p,h.Id),"Основание",true)).Concat(plan.Parts.Where(x=>x.Planned!=null).Select(x=>new SceneBox(x.Planned!,x.Part.Name,false,x.Part.Kind==PartKinds[5]))).ToList();});
    internal Group ReplaceCustom(Guid id,CustomRecipe recipe,Placement3D point)=>WithReplacement(id,recipe,point,(p,old,excluded)=>CommitReplacement(p,old,CreateCustomInternal(recipe,point,id,excluded)));
    private Group CommitReplacement(IProject p,Group old,Group replacement){Guid id=old.Id;var newObjects=Objects(p);var created=replacement.Parts.Select(i=>(newObjects[i.Id].Id,i.Id)).ToList();
        try{var source=ReplacementSource(p,id);FastenerCore.Cleanup(p,source.Parts);}
        catch(NativeCore.RollbackFailure){throw;}
        catch(Exception ex){var current=Objects(p);if(!old.Parts.All(i=>current.ContainsKey(i.Id)))throw new NativeCore.RollbackFailure("Не подтверждено полное сохранение старого узла после ошибки. Не сохраняйте проект.",ex);try{FastenerCore.Cleanup(p,created);}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось удалить новый узел после отказа замены. Не сохраняйте проект.",new AggregateException(ex,cleanup));}throw;}
        if(Groups(p).ContainsKey(id)||!Groups(p).ContainsKey(replacement.Id))throw new NativeCore.RollbackFailure("Не подтверждён состав после замены. Проверьте проект перед сохранением.",new InvalidOperationException("Некорректный состав"));return replacement;
    }

}
