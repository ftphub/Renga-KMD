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
local function holes(s,q,d,t,inside)
  for i,a in ipairs(q) do
    check(inside(a[1],a[2],d/2),'Hole outside plate or touching edge: '..i)
    for j=1,i-1 do local b=q[j]; check((a[1]-b[1])^2+(a[2]-b[2])^2>(d+eps)^2,'Holes overlap or touch') end
    s=Subtract(s,cyl(d,t+2,a[1],a[2],-1))
  end return s
end

local a,g=p.Dimensions,p.Holes
local s=block(a.Width,a.Height,a.Thickness)
add(holes(s,grid(g,a.Width,a.Height),g.Diameter,a.Thickness,function(x,y,r) return insideRect(x,y,r,a.Width,a.Height) end))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
