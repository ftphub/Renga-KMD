using System.IO;
using Renga;
namespace RengaKMD.Lab;
internal sealed partial class FullLab
{
    private void Run060(){Test("UI-приёмка: реальные обработчики кнопок, корректные отказы, отчёт покрытия",()=>{
        Require(material>0,"Нет контрольного материала");var baseline=NativeCore.Snapshot(m);
        int cs=NativeCore.Style(p,p.ColumnStyles,EntityTypes.ColumnStyle,NativeCore.Rectangle,tag+"-UI-col",NativeCore.ShapeValues(NativeCore.Rectangle,200,200));int bs=NativeCore.Style(p,p.BeamStyles,EntityTypes.BeamStyle,NativeCore.Rectangle,tag+"-UI-beam",NativeCore.ShapeValues(NativeCore.Rectangle,160,160));
        // Separate test strip, not the existing 1.0.3 fixture area. User must choose a free zone.
        IModelObject Col(double x,double z=20){var pos=Shift(At(x,53000,z));var o=NativeCore.StagedObject(p,m,EntityTypes.Column,pos,level,Parameters.ColumnStyleId,cs,Parameters.ColumnHeight,800,material,tag+"-UI-C");var b=ConnectionCore.MeshBounds(p,o.Id);double dx=pos.Origin.X-b.CX,dy=pos.Origin.Y-b.CY,dz=pos.Origin.Z-b.Z0;if(Math.Abs(dx)+Math.Abs(dy)+Math.Abs(dz)>.01)Tx(()=>{var lo=(ILevelObject)Obj(m,o.Id);var q=lo.GetPlacement();q.Move(V(dx,dy,dz));lo.SetPlacement(q);},m);return Obj(m,o.Id);}
        var c=Col(0);var other=Col(1500);var host=Col(3000);var batch1=Col(4500);var batch2=Col(6000);var baseCol=Col(7500);
        var a=NativeCore.CreateBeam(app,p,m,Shift(At(0,55000,600)),level,bs,material,800,tag+"-UI-BA",false);var b=NativeCore.CreateBeam(app,p,m,Shift(At(840,55000,600)),level,bs,material,800,tag+"-UI-BB",false);
        int referencePlate=referenceStyle>0?NativeCore.Plate(p,m,Shift(At(9000,55000,0)),level,referenceStyle,material,20,tag+"-UI-REF").Id:stdl==null?0:stdl.Create(stdl.PlateTemplate(),FastenerCore.PlateValues(400,400,20,300,300,28),Shift(At(9000,55000,0)),level).Id;
        var origin=Shift(At(0,58000,0)).Origin;var f=new BetaWindow.UiFixtures(c.Id,other.Id,a.Id,b.Id,host.Id,batch1.Id,batch2.Id,referenceStyle,referencePlate,baseCol.Id,cs,numberingFixtures.Where(k=>k.Key!="reserve").Select(k=>k.Value).ToArray(),shipRoots,origin.X,origin.Y);
        var win=new BetaWindow(app,pluginFolder);try{win.Show();var text=win.AuditCommands(Path.Combine(dir,"ui-audit"),f,includeIfc);var after=NativeCore.Snapshot(m);Need(baseline.All(k=>after.TryGetValue(k.Key,out var v)&&v==k.Value),"Потерян исходный объект до UI-приёмки");return text;}finally{win.Close();}
    },true);}
}
