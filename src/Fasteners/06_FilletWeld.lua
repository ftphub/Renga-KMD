-- Renga STDL; millimetres. Nominal simplified geometry, no threads.
local p = Style.GetParameterValues()
local model = ModelGeometry()
local function cyl(d, h, z)
    return CreateRightCircularCylinder(d / 2, h):Shift(0, 0, z)
end
local function hex(s, h, z)
    local pts = {}
    local r = s / math.sqrt(3)
    for i = 0, 5 do
        local a = i * math.pi / 3
        pts[#pts + 1] = Point2D(r * math.cos(a), r * math.sin(a))
    end
    return CreateRightPrism(pts, h):Shift(0, 0, z)
end
local function ring(outer, inner, h, z)
    return Subtract(cyl(outer, h, z), cyl(inner, h + 2, z - 1))
end
local function nut(s, d, h, z)
    return Subtract(hex(s, h, z), cyl(d, h + 2, z - 1))
end
local function add(solid)
    model:AddSolid(solid)
end
local K, L = p.Dimensions.Leg, p.Dimensions.Length
add(CreateRightPrism({Point2D(0, 0), Point2D(K, 0), Point2D(0, K)}, L))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
