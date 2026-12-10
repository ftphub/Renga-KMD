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
local sizes = {
    M8 = {13, 5.3, 6.8, 8.4, 16, 1.6},
    M10 = {16, 6.4, 8.4, 10.5, 20, 2},
    M12 = {18, 7.5, 10.8, 13, 24, 2.5},
    M14 = {21, 8.8, 12.8, 15, 28, 2.5},
    M16 = {24, 10, 14.8, 17, 30, 3},
    M20 = {30, 12.5, 18, 21, 37, 3},
    M24 = {36, 15, 21.5, 25, 44, 4},
    M30 = {46, 18.7, 25.6, 31, 56, 4},
    M36 = {55, 22.5, 31, 37, 66, 5},
}
local key = p.Dimensions.Diameter
local d = tonumber(string.sub(key, 2))
local v = assert(sizes[key], "Unknown diameter")
local s, k, m, wi, wo, wt = table.unpack(v)
local L = p.Dimensions.Length
add(Unite(hex(s, k, -k), cyl(d, L, 0)))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
