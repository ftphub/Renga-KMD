-- Renga STDL 1.0; units mm, local origin as documented. No imported geometry.
local p=Style.GetParameterValues()
local model=ModelGeometry()
local eps=0.00001
local function check(ok,msg) if not ok then error(msg) end end
local function add(s) model:AddSolid(s) end
local function cyl(d,h,x,y,z)
  check(d>0 and h>0,'Cylinder dimensions must be positive')
  return CreateRightCircularCylinder(d/2,h):Shift(x or 0,y or 0,z or 0)
end
local function block(w,h,t,x,y,z)
  check(w>0 and h>0 and t>0,'Block dimensions must be positive')
  return CreateBlock(w,h,t):Shift(x or 0,y or 0,z or 0)
end
local function poly(q,t,z)
  local a={} for i,v in ipairs(q) do a[i]=Point2D(v[1],v[2]) end
  return CreateRightPrism(a,t):Shift(0,0,z or 0)
end
local function ring(od,id,t,x,y,z)
  check(od>id and id>0,'Outer diameter must exceed bore')
  return Subtract(cyl(od,t,x,y,z),cyl(id,t+2,x,y,(z or 0)-1))
end
local function hex(s,t,x,y,z)
  local q={} for i=0,5 do local a=i*math.pi/3; q[#q+1]={s/math.sqrt(3)*math.cos(a),s/math.sqrt(3)*math.sin(a)} end
  return poly(q,t,z):Shift(x or 0,y or 0,0)
end
local function nut(d,s,t,x,y,z)
  check(s>d,'Nut across flats must exceed rod diameter')
  return Subtract(hex(s,t,x,y,z),cyl(d,t+2,x,y,z-1))
end
local function line(a,b) return CreateLineSegment3D(Point3D(table.unpack(a)),Point3D(table.unpack(b))) end
local function arc(a,b,c) return CreateArc3DByThreePoints(Point3D(table.unpack(a)),Point3D(table.unpack(b)),Point3D(table.unpack(c))) end
local function sweep(d,curves)
  return CreateSweptDiskSolid(d/2,0,CreateCompositeCurve3D(curves))
end
local function stack(d,s,m,wo,wi,wt,n,w,x,y,z,down)
  local sign=down and -1 or 1
  local used=0
  if w then add(ring(wo,wi,wt,x,y,z+(down and -wt or 0))); used=wt end
  for i=1,n do add(nut(d,s,m,x,y,z+sign*used+(down and -m or 0))); used=used+m end
  return used
end

local a,h=p.Dimensions,p.Hardware; local d,r,l=a.Diameter,a.Spacing/2,a.Leg
check(r>d/2 and a.Free<l,'U bend/leg invalid')
add(sweep(d,{line({-r,0,l},{-r,0,0}),arc({-r,0,0},{0,0,-r},{r,0,0}),line({r,0,0},{r,0,l})}))
local z=l-a.Free; local needed=(h.Washer and h.WasherT or 0)+h.NutCount*h.NutHeight
check(needed<=a.Free and (not h.Washer or h.WasherID>=d),'Hardware does not fit')
check(2*r>math.max(h.Washer and h.WasherOD or 0,h.NutCount>0 and 2*h.Across/math.sqrt(3) or 0),'Hardware overlaps')
if h.Plate then
  check(z>=h.PlateT and h.PlateWidth>2*r+d+2 and h.PlateHeight>d+2,'Plate does not fit')
  local s=block(h.PlateWidth,h.PlateHeight,h.PlateT,0,0,z-h.PlateT)
  for _,x in ipairs({-r,r}) do s=Subtract(s,cyl(d+2,h.PlateT+2,x,0,z-h.PlateT-1)) end; add(s)
end
for _,x in ipairs({-r,r}) do stack(d,h.Across,h.NutHeight,h.WasherOD,h.WasherID,h.WasherT,h.NutCount,h.Washer,x,0,z,false) end

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
