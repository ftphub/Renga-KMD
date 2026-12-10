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

local a,h=p.Dimensions,p.Hardware
local d,R,H,D,F=a.Diameter,a.Radius,a.Projection,a.Depth,a.Foot
check(R>d/2 and D>R,'Bend radius/depth too small')
local bottom=-D; local z=bottom+R; local k=R/math.sqrt(2)
local q={line({0,0,H},{0,0,z}),arc({0,0,z},{R-k,0,z-k},{R,0,bottom})}
local x2=nil
if a.Shape=='L' then
  check(F>0,'Foot must be positive'); q[#q+1]=line({R,0,bottom},{R+F,0,bottom})
elseif a.Shape=='J' then
  check(F>0 and z+F<0,'J hook must end below base')
  q[#q+1]=arc({R,0,bottom},{R+k,0,z-k},{2*R,0,z})
  q[#q+1]=line({2*R,0,z},{2*R,0,z+F})
else
  check(a.Spacing>=2*R,'U spacing must be >= 2R')
  x2=a.Spacing
  if x2>2*R+eps then q[#q+1]=line({R,0,bottom},{x2-R,0,bottom}) end
  q[#q+1]=arc({x2-R,0,bottom},{x2-R+k,0,z-k},{x2,0,z})
  q[#q+1]=line({x2,0,z},{x2,0,H})
end
add(sweep(d,q))
check((h.Washer and h.WasherT or 0)+h.NutCount*h.NutHeight<=H,'Hardware exceeds projection')
check(not h.Washer or h.WasherID>=d,'Washer bore too small')
if x2 then check(x2>math.max(h.Washer and h.WasherOD or 0,h.NutCount>0 and 2*h.Across/math.sqrt(3) or 0),'Hardware overlaps between legs') end
stack(d,h.Across,h.NutHeight,h.WasherOD,h.WasherID,h.WasherT,h.NutCount,h.Washer,0,0,0,false)
if x2 then stack(d,h.Across,h.NutHeight,h.WasherOD,h.WasherID,h.WasherT,h.NutCount,h.Washer,x2,0,0,false) end

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
