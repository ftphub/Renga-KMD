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
local function rx(s,a) return s:Rotate(CreateXAxis3D(),a) end
local function ry(s,a) return s:Rotate(CreateYAxis3D(),a) end
local function grid(g,w,h)
  local q={} if g.NX==0 or g.NY==0 then return q end
  local sx,sy=g.StepX,g.StepY
  local x0,y0
  if g.Mode=='Margins' then
    sx=g.NX>1 and (w-g.Left-g.Right)/(g.NX-1) or 0
    sy=g.NY>1 and (h-g.Bottom-g.Top)/(g.NY-1) or 0
    x0=g.NX>1 and -w/2+g.Left or (g.Left-g.Right)/2
    y0=g.NY>1 and -h/2+g.Bottom or (g.Bottom-g.Top)/2
  else
    x0=-(g.NX-1)*sx/2; y0=-(g.NY-1)*sy/2
  end
  check((g.NX==1 or sx>0) and (g.NY==1 or sy>0),'Hole step must be positive')
  for j=0,g.NY-1 do for i=0,g.NX-1 do q[#q+1]={x0+i*sx+g.OffsetX,y0+j*sy+g.OffsetY} end end
  return q
end
local function insideRect(x,y,r,w,h) return math.abs(x)+r<w/2-eps and math.abs(y)+r<h/2-eps end

local a=p.Dimensions; local x,y,t,l=a.LegX,a.LegY,a.Thickness,a.Length
check(x>t and y>t,'Legs must exceed thickness')
local s=poly({{0,0},{x,0},{x,t},{t,t},{t,y},{0,y}},l)
local function cut(g,leg,side)
  local q=grid(g,leg-t,l); local d=g.Diameter
  -- Grid coordinates are centered on the exposed flat of each leg.
  for i,v in ipairs(q) do local u,z=v[1],v[2]
    check(insideRect(u,z,d/2,leg-t,l),'Hole outside flat leg')
    for j=1,i-1 do local b=q[j]; check((u-b[1])^2+(z-b[2])^2>(d+eps)^2,'Holes overlap') end
    local tool=cyl(d,t+2)
    if side==1 then tool=rx(tool,-math.pi/2):Shift((leg+t)/2+u,-1,l/2+z)
    else tool=ry(tool,math.pi/2):Shift(-1,(leg+t)/2+u,l/2+z) end
    s=Subtract(s,tool)
  end
end
cut(p.HolesX,x,1); cut(p.HolesY,y,2); add(s)

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
