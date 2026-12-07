"""Optional regeneration, requires cadquery. All sizes are lab-only, mm."""
from pathlib import Path
import cadquery as cq
out=Path(__file__).parent/'src'/'Fixtures'
out.mkdir(parents=True,exist_ok=True)
shapes={
 'plate_4holes':cq.Workplane('XY').rect(400,400).extrude(20).faces('>Z').workplane().pushPoints([(-150,-150),(-150,150),(150,-150),(150,150)]).hole(26),
 'plate_rect_hole':cq.Workplane('XY').rect(300,250).extrude(16).faces('>Z').workplane().rect(50,30).cutThruAll(),
 'bolt_M24_simplified':cq.Workplane('XY').circle(12).extrude(80).union(cq.Workplane('XY').polygon(6,36/0.8660254037844386).extrude(-15)),
 'nut_M24_simplified':cq.Workplane('XY').polygon(6,36/0.8660254037844386).extrude(19).faces('>Z').workplane().hole(24),
 'washer_M24_simplified':cq.Workplane('XY').circle(22).circle(13).extrude(4),
 'anchor_M24_simplified':cq.Workplane('XY').circle(12).extrude(250),
 'gusset':cq.Workplane('XY').polyline([(0,0),(180,0),(0,150)]).close().extrude(10),
 'weld_surrogate':cq.Workplane('YZ').polyline([(0,0),(6,0),(0,6)]).close().extrude(120),
}
for name,shape in shapes.items():
 s=shape.val(); assert s.isValid() and s.Volume()>0
 cq.exporters.export(shape,str(out/(name+'.step')))
 print(name,round(s.Volume(),3),s.BoundingBox().xlen,s.BoundingBox().ylen,s.BoundingBox().zlen)
