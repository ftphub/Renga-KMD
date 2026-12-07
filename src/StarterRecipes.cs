namespace RengaKMD.Lab;

internal sealed partial class ModelNodesCore
{
    // Free-placement editable examples, not engineering designs. No claim of verified welds or holes.
    internal static List<CustomRecipe> StarterRecipes(){var p=DefaultPart();CustomRecipe R(string name,params CustomPart[] parts)=>new(name,Anchors[0],parts.ToList(),false);return [
        R("Заготовка · опорная пластина и два ребра",p with{Name="База",Width=400,Height=400,Thickness=20},p with{Name="Левое ребро",X=-100,Z=90,Axis=0,Width=120,Height=140,Thickness=10},p with{Name="Правое ребро",X=90,Z=90,Axis=0,Width=120,Height=140,Thickness=10}),
        R("Заготовка · составной уголок",p with{Name="Горизонтальная полка",Width=120,Height=100,Thickness=8},p with{Name="Вертикальная полка",Y=-50,Z=68,Axis=1,Width=120,Height=120,Thickness=8}),
        R("Заготовка · фасонка для связей",p with{Name="Опора",Width=250,Height=250,Thickness=10},p with{Name="Треугольная фасонка",Kind=PartKinds[1],Z=85,Axis=0,Width=180,Height=150,Thickness=10}),
        R("Заготовка · парные боковые накладки",p with{Name="Накладка 1",X=-80,Axis=0,Width=200,Height=160,Thickness=12},p with{Name="Накладка 2",X=80,Axis=0,Width=200,Height=160,Thickness=12}),
        R("Заготовка · фасонка со скосом",p with{Name="Фасонка",Kind=PartKinds[2],Axis=0,Width=250,Height=200,Thickness=12,Bevel=60}),
        R("Заготовка · две торцевые пластины",p with{Name="Первая пластина",Axis=0,Width=400,Height=400,Thickness=20},p with{Name="Вторая пластина",X=20,Axis=0,Width=400,Height=400,Thickness=20})
    ];}
}
