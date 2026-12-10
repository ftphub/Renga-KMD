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
local function rz(s,a) return s:Rotate(CreateZAxis3D(),a) end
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

local a,g=p.Dimensions,p.Holes
local t,w,h=a.Thickness,a.Width,a.Height
local s=block(w,h,t)
local d,l=g.Diameter,g.SlotLength
check(l>=d,'Slot length must be at least its width')
local r,k=d/2,(l-d)/2
local angle=math.rad(g.Angle); local c,v=math.cos(angle),math.sin(angle)
local q=grid(g,w,h)
-- Conservative separation: bounding circles of slots must not touch.
for i,o in ipairs(q) do local x,y=o[1],o[2]
  check(insideRect(x-k*c,y-k*v,r,w,h) and insideRect(x+k*c,y+k*v,r,w,h),'Slot crosses plate edge')
  for j=1,i-1 do local b=q[j]; check((x-b[1])^2+(y-b[2])^2>(l+eps)^2,'Slot bounding circles overlap') end
  local cut=cyl(d,t+2,x-k*c,y-k*v,-1)
  if k>eps then
    cut=Unite(cut,rz(block(2*k,d,t+2,0,0,-1),angle):Shift(x,y,0))
    cut=Unite(cut,cyl(d,t+2,x+k*c,y+k*v,-1))
  end
  s=Subtract(s,cut)
end
add(s)

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
