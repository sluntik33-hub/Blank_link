using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlankLink.Client;

internal sealed record WallpaperInfo(int Id, string Title, string Category, params PhotoCue[] Layers)
{
    WeakReference<BitmapSource>? thumbnail;

    // WPF binds only realised tiles. Recycling a tile must release its pixels.
    public ImageSource Thumbnail
    {
        get
        {
            if (thumbnail != null && thumbnail.TryGetTarget(out var source)) return source;
            var bitmap = PhotoFrames.Read(Id, 288);
            thumbnail = new(bitmap);
            return bitmap;
        }
    }

    public bool Equals(WallpaperInfo? other) => other?.Id == Id;
    public override int GetHashCode() => Id;
}

internal enum PhotoMotion
{
    Fog, Glow, Gleam, Stars, Dust, Snow, Rain, Petals, Sparks, Water, Orbit, Spray, Rays, Tide
}

// Percentage coordinates relative to the complete 16:9 frame, before window cropping.
// A ray or a gleam uses two endpoints. A glow or an orbit uses a centre and radii.
// Other cues use the top-left and the extent of the moving part of this specific photo.
internal readonly record struct PhotoCue(PhotoMotion Motion, uint Tint, double X, double Y,
    double W, double H, int Count, double Rate, double Strength);

internal static class WallpaperCatalog
{
    const string Nature = "Природа", City = "Города", Legend = "Фэнтези", Anime = "Аниме",
        Cosmos = "Космос", Art = "Арт", Pets = "Животные";
    const uint Ice = 0xc3e7ff, Milk = 0xfff8ec, Gold = 0xffcf78, Red = 0xec2339, Silver = 0xe7eeff;

    static PhotoCue Fog(double x, double y, double w, double h, uint tint = Silver, double rate = 1) =>
        new(PhotoMotion.Fog, tint, x,y,w,h,4,rate,.19);
    static PhotoCue Glow(double x, double y, double radius, uint tint, double power = .36, double rate = 1) =>
        new(PhotoMotion.Glow, tint, x,y,radius,1.778*radius,1,rate,power);
    static PhotoCue Gleam(double x, double y, double endX, double endY, uint tint = Milk, double rate = 1) =>
        new(PhotoMotion.Gleam, tint, x,y,endX,endY,1,rate,.84);
    static PhotoCue Stars(double x, double y, double w, double h, uint tint = Silver, int n = 46) =>
        new(PhotoMotion.Stars, tint, x,y,w,h,n,1,.84);
    static PhotoCue Dust(double x, double y, double w, double h, uint tint, int n = 26, double rate = 1) =>
        new(PhotoMotion.Dust, tint, x,y,w,h,n,rate,.85);
    static PhotoCue Snow(double x=0, double y=0, double w=100, double h=100, int n=70) =>
        new(PhotoMotion.Snow, 0xf2f9ff, x,y,w,h,n,1,.79);
    static PhotoCue Rain(double wind=-.18, int n=85) =>
        new(PhotoMotion.Rain, 0xe8f1ff, 0,0,100,100,n,wind,.31);
    static PhotoCue Petals(double x, double y, double w, double h, uint tint, int n=22, double wind=1) =>
        new(PhotoMotion.Petals, tint, x,y,w,h,n,wind,.93);
    static PhotoCue Sparks(double x, double y, double w, double h, uint tint=0xff8438, int n=30) =>
        new(PhotoMotion.Sparks, tint, x,y,w,h,n,1,.96);
    static PhotoCue Water(double x, double y, double w, double h, uint tint=Milk, int n=55) =>
        new(PhotoMotion.Water, tint, x,y,w,h,n,1,.58);
    static PhotoCue Orbit(double x, double y, double rx, double ry, uint tint=Ice, double tilt=0) =>
        new(PhotoMotion.Orbit, tint, x,y,rx,ry,30,tilt,.8);
    static PhotoCue Spray(double x, double y, double w, double h, uint tint=Silver) =>
        new(PhotoMotion.Spray, tint, x,y,w,h,44,1,.52);
    static PhotoCue Rays(double x, double y, double endX, double endY, uint tint=Milk) =>
        new(PhotoMotion.Rays, tint, x,y,endX,endY,5,1,.16);
    static PhotoCue Tide(double x, double y, double endX, double endY, uint tint) =>
        new(PhotoMotion.Tide, tint, x,y,endX,endY,52,1,.67);

    internal static IReadOnlyList<WallpaperInfo> All { get; } = Array.AsReadOnly<WallpaperInfo>(
    [
        new(5528, "Синий клинок", Legend, Glow(20,50,9,0x1bbfff), Gleam(74,81,98,90,0x56e1ff), Dust(31,26,68,64,0x68ceff)),
        new(5529, "Париж", City, Fog(0,-8,100,39,0x9ca5e3), Glow(35,12,8,Gold), Gleam(23,66,74,31,Gold,.52)),
        new(5530, "На привале", Art, Fog(0,-7,100,30), Petals(2,23,95,65,0xffdb68,14,-1.25)),
        new(5531, "Тихий дом", City, Glow(49,56,8,Gold,.28), Glow(24,73,6,0xffdc99), Dust(18,42,76,51,Gold,21,.58), Stars(32,0,35,27,Ice,13)),
        new(5532, "Отлив", Nature, Glow(53,21,10,Ice), Fog(5,24,90,17,0x8dbcd6), Water(46,39,15,37,Ice), Water(68,47,29,30,0x81b9de,22)),
        new(5533, "Альпийский", Nature, Fog(-9,33,67,22), Fog(46,39,63,28,Milk,.7), Rays(19,0,50,56,Gold), Snow(42,19,44,37,24)),
        new(5534, "Кучевые", Nature, Fog(-6,23,100,43,Milk,1.4), Fog(19,53,85,33,0xedcda4,-.9), Rays(87,-7,51,84)),
        new(5535, "Радиомачта", City, Glow(50,29,5,0xff4a88,.61,2.1), Fog(0,39,100,29,0xf060a4), Rain(-.1,52)),
        new(5536, "Сквозь ветви", Nature, Glow(50,50,13,Milk), Fog(8,21,85,32,0xd5c0ba), Dust(32,21,52,64,Milk,16,.55)),
        new(5537, "Собор", City, Rain(-.19,116), Glow(59,7,9,Milk), Fog(1,63,98,33,0xb7c2cf)),
        new(5538, "Полночь", Legend, Fog(31,18,70,25,Ice), Glow(81,26,14,Ice), Rain(-.14,80), Water(78,49,12,12,Ice,18)),
        new(5539, "Фонарь", Art, Fog(-6,0,103,34,0xdbe2ee,1.3), Glow(72,40,9,Milk,.59,1.7), Dust(60,25,34,47,Milk,19)),
        new(5540, "Доломиты", Nature, Fog(-10,16,76,28), Fog(38,-12,71,41,Milk,-.65), Snow(15,9,83,70,32)),
        new(5541, "Подземелье", Legend, Glow(26,15,10,Red,.43,2.3), Sparks(15,0,26,26), Gleam(37,13,45,47)),
        new(5542, "Секвойи", Nature, Rays(59,1,34,91,Silver), Dust(16,12,64,81,Silver,42), Fog(12,66,78,27,0x939fa9)),
        new(5543, "Старый мост", City, Rain(.13,96), Fog(1,2,99,26,0xcac9c4), Water(0,67,22,26,Silver,23)),
        new(5545, "Розовый пруд", Nature, Fog(-9,32,114,32,0xdac6d5,.56), Water(17,54,60,25,0xffecf8), Dust(13,20,79,49,Milk,18)),
        new(5546, "Крепость", City, Fog(-5,-9,109,40,0x888a9d), Water(71,76,14,18,0xece3d6,24), Petals(16,38,78,53,0x8b5228,18)),
        new(5547, "Кувшинки", Nature, Water(1,43,59,39,Ice), Dust(14,32,81,28,0xffef99,23), Fog(10,30,77,13,0xa9d9c6)),
        new(5548, "Ветер", Nature, Fog(15,45,97,30,0xe9f2f5,-1.4), Petals(12,19,89,61,0x58864b,29,-1.9)),
        new(5549, "Вечерняя мгла", Legend, Fog(0,35,110,37,0xefd2de), Glow(77,31,7,Milk), Stars(42,3,56,37,0xfad2ec,22)),
        new(5550, "Три окна", City, Glow(50,50,5,0x18e1ff,.55,2), Glow(55,45,4,Ice), Fog(17,-4,90,36,0xcb6594), Rain(-.13,54)),
        new(5551, "Синий час", Nature, Glow(55.4,44,12,Ice), Water(46,48,20,34,Milk,68), Tide(2,79,99,96,0xa2e1ff), Fog(-5,25,108,17,Ice)),
        new(5552, "Проводник", Legend, Glow(66,60,14,Milk,.62), Dust(53,41,31,44,0xd4ffbf,38), Fog(0,15,100,31)),
        new(5553, "Шпили", City, Glow(45,48,9,0x91acff), Fog(12,35,88,22,0xabbcec), Snow(0,0,100,100,46)),
        new(5554, "Ангел", Art, Fog(-13,-3,122,42,0x62697c,1.3), Rays(78,4,56,77), Snow(2,7,97,94,50)),
        new(5555, "Руины", Legend, Fog(0,22,98,53,0x9670ee,.82), Glow(57,66,13,0x95adff), Dust(8,29,83,62,0x9ebdff,32)),
        new(5556, "За деревьями", Nature, Fog(-2,43,108,32,0x8a88fc), Glow(60,57,14,0xc5cfff), Dust(19,32,72,60,0xb6b8ff,39)),
        new(5557, "Готика", Legend, Fog(-15,19,77,37), Fog(29,55,82,39,0xd0d5e0,-.8), Rain(-.29,100), Glow(84,4,13,Milk)),
        new(5558, "Алый воздух", City, Fog(1,3,113,38,0xff6524), Dust(1,25,99,67,0xffb875,42,1.6)),
        new(5559, "Чёрный лес", Nature, Rays(34,5,6,87), Fog(-4,37,105,30,0xb9bec6), Dust(27,10,69,71,Milk,31)),
        new(5560, "Ветряки", Nature, Water(1,27,99,67,0xd4fbff,94), Fog(-4,-6,111,25,0xbfe9ff), Gleam(58,5,56,27,Milk,.6)),
        new(5561, "Тёплый свет", City, Glow(82,40,12,Gold), Glow(59,55,9,0xfcbc68), Rain(.13,80), Water(56,85,24,15,Gold,24)),
        new(5562, "Водопад", Nature, Spray(22,31,12,63), Spray(39,70,12,28), Fog(0,-2,94,61), Fog(5,77,58,27,Ice,-1.4)),
        new(5563, "Прибой", Nature, Tide(1,86,86,63,Milk), Water(2,50,86,19,Ice,62), Fog(17,-4,93,26,Ice)),
        new(5564, "Дозор", Legend, Gleam(7,33,51,39), Fog(1,-2,98,36,0xb7c9bb), Dust(31,43,69,55,0xffdc89,39,1.3)),
        new(5565, "Из тени", Anime, Glow(62,42,4,0xa9d8ee,.37), Gleam(76,51,86,52), Dust(32,5,68,64,0xf5cdd1,21,.55)),
        new(5566, "Призраки", Anime, Fog(15,9,83,60,0x8994ac,1.6), Fog(26,52,80,40,0x34304d,-.6), Snow(7,5,96,95,39)),
        new(5567, "Серебро", Anime, Gleam(57,22,92,54), Dust(39,14,61,73,Silver,31,1.3), Glow(34,32,6,Silver)),
        new(5568, "Ирбис", Pets, Snow(-3,-8,106,108,97), Fog(-6,4,78,32,Ice), Rays(19,2,47,75,Ice)),
        new(5569, "Маска они", Anime, Gleam(64,49,76,15,Silver), Glow(84,42,4,Red), Dust(2,7,97,89,0xe2cccd,23)),
        new(5570, "Вереск", Nature, Fog(-6,-5,113,48,0xbeb8c3), Petals(9,31,94,59,0xf62658,30,-1.2), Water(20,71,22,27,Silver,23)),
        new(5571, "Эфир", Anime, Glow(51,46,16,0xa7b9ff), Stars(5,2,92,96,0xc3bbff), Orbit(54,48,23,16,0xd4e5ff,-.49)),
        new(5572, "Полнолуние", Anime, Glow(56,42,26,Ice,.31), Fog(1,37,96,21,0xc4ecff), Petals(13,36,83,57,0xeaefdf,19,-1.5)),
        new(5573, "Иней", Anime, Snow(5,0,96,100,47), Glow(82,51,6,0x89b3ff,.26), Gleam(94,8,91,69,Ice,.72)),
        new(5574, "Сакура", Anime, Petals(68,3,33,99,0xffdfef,24,-.58), Petals(-5,15,36,83,Milk,11), Dust(1,2,96,93,0xffc7ea,17)),
        new(5575, "Светлячки", Nature, Dust(2,34,94,58,0xffed56,59,.54), Glow(50,38,10,0xffefa8), Fog(13,52,76,31,0xc8d891,.6)),
        new(5576, "Звёздный взор", Anime, Gleam(34,40,47,43), Glow(42,43,6,0xd7e9ff,.6), Stars(2,58,82,39,Milk,27), Fog(-1,62,47,31)),
        new(5577, "Грот", Nature, Rays(59,4,40,85,0xfef5bd), Dust(8,27,80,62,0xffeb93,33), Petals(26,14,72,65,0x93af52,13)),
        new(5578, "Ронин", Anime, Gleam(45,99,84,38,0xffce98), Sparks(39,20,60,75,0xfb975a,28), Glow(48,33,6,0xff5d24,.23)),
        new(5579, "Катана", Legend, Gleam(3,40,67,81,Milk,.75), Dust(2,12,91,79,0xded47f,29), Fog(3,18,89,29,0x677794)),
        new(5580, "Ворон", Anime, Petals(-2,3,105,98,0x90263e,21,1.3), Dust(7,13,87,75,0xffd5bb,20), Gleam(61,14,66,34)),
        new(5581, "Проём", Nature, Fog(-2,47,110,28), Tide(2,78,73,70,0xd3e6ee), Rain(-.19,40)),
        new(5582, "Обет", Art, Petals(27,10,49,84,Milk,16,.47), Gleam(1,39,42,76), Glow(51,21,9,Milk,.24)),
        new(5583, "Голубая луна", Nature, Fog(-5,15,110,45,0x4c79e9), Glow(60,42,24,0x62adff,.43), Water(45,69,33,30,0x8ac8ff,69), Stars(2,5,60,28,Ice,23)),
        new(5584, "Притяжение", Art, Glow(49,44,10,Silver,.22), Gleam(44,40,55,47), Orbit(50,49,15,15,Silver,-.36)),
        new(5585, "Бриз", Nature, Water(43,56,56,11,Ice,37), Petals(5,2,92,81,0xa3d249,23,1.25), Rays(48,3,36,89,0xeaffab)),
        new(5586, "Касание", Cosmos, Stars(3,3,94,92,Silver,64), Glow(51,52,9,0xcbe1ff), Gleam(33,75,72,23,Ice,.75)),
        new(5587, "Красный след", Art, Dust(0,3,43,94,0x8a282a,28), Petals(37,13,13,83,0x9c101b,9,.36)),
        new(5588, "Паркинг", City, Glow(27,66,7,0xaedaff,.53), Glow(75,61,6,Ice), Gleam(11,44,49,44), Gleam(55,43,91,49,Ice,.77)),
        new(5589, "Бойцовский", Art, Sparks(0,4,27,90,Red,26), Sparks(73,5,27,88,0xff4758,30)),
        new(5590, "На рейде", Pets, Water(-2,0,104,34,Milk,84), Water(55,34,45,50,Ice,55), Water(0,35,20,50,Ice,21)),
        new(5591, "Красный глаз", Anime, Glow(40,78,9,Red,.58,1.53), Orbit(69,76,4,7,0xff4242), Sparks(28,57,48,44,Red,32)),
        new(5592, "В сумерках", Nature, Glow(66,22,10,0xffcccb), Fog(-4,39,109,23,0xcb99e6), Dust(0,47,96,47,0xffc6ef), Petals(-7,1,77,83,0xc288d2,13)),
        new(5593, "Шёлк", Art, Glow(62,51,5,Silver,.27), Gleam(60,54,67,52), Dust(2,5,95,88,Milk,27,.56)),
        new(5594, "Лагуна", Nature, Water(9,65,79,22,0xaeecff,47), Rays(53,3,37,85), Petals(1,0,94,97,0x96a654,15,1.1)),
        new(5595, "Импульс", Anime, Glow(44,55,8,0x80b4ff,.64,1.8), Sparks(28,5,44,93,0xc3e6ff,43), Gleam(39,17,69,15)),
        new(5596, "На склоне", Pets, Fog(26,-15,81,45), Rays(79,-6,57,79,0xfde5a8), Dust(3,46,94,52,Milk,41,1.4)),
        new(5597, "Кости", Anime, Gleam(0,35,100,35,0xff4b51,1.26), Glow(57,34,8,Red,.46), Dust(0,4,99,92,Red,37,1.34)),
        new(5598, "Мотылёк", Art, Dust(11,6,84,93,Milk,34,.5), Gleam(62,50,85,12), Glow(51,49,9,0xe0daff,.29)),
        new(5600, "Багряный сад", Legend, Petals(0,49,104,53,Red,38,-1.6), Fog(8,5,89,38,0xecebf2), Glow(74,38,16,Silver,.26)),
        new(5601, "Горизонт", Cosmos, Orbit(63,55,35,4,0x7ed7ff,-.105), Glow(60,54,14,0x86ecff,.54), Stars(0,0,41,45,0x9caaff), Gleam(48,59,98,48,Ice)),
        new(5602, "За елями", Cosmos, Fog(0,54,106,28,0xc5aea2), Glow(72,20,19,0xfde5b4,.31), Stars(0,1,22,51,Milk,28), Snow(0,39,100,61,39)),
        new(5603, "Затмение", Cosmos, Stars(0,0,73,100,Silver,62), Glow(86,1,29,Milk,.32), Orbit(50,51,11,4,Silver,-.56)),
        new(5604, "Шторм", Nature, Rain(.43,122), Fog(-17,11,126,56,0x90b9cc,-1.85), Glow(87,48,21,0xcde6ef,.25,1.6)),
        new(5605, "Тайный сад", Nature, Glow(49,33,17,0xa8ffe5,.4), Dust(16,12,69,71,0xabffcb,44,.68), Rays(57,0,16,93,0x8eeeff), Fog(1,39,94,18,0x92d6fe)),
        new(5606, "Память", Art, Dust(12,35,76,50,Silver,62,1.73), Stars(2,1,49,51,Milk,21), Fog(-1,73,60,18,Silver)),
        new(5607, "Неоновый берег", Nature, Tide(35,99,62,56,0x009dff), Tide(62,56,63,12,0x285bff), Water(32,54,26,23,0x266cff,30), Glow(59,58,8,0x073df8,.42)),
        new(5608, "Чаща", Nature, Fog(15,2,87,77,0x5c82a0,.6), Rays(72,10,51,86,0x7c9bc8), Dust(11,34,84,54,0x93caff,39,.63)),
        new(5609, "Вспышка", Anime, Glow(52,41,8,Milk,.5,1.63), Gleam(35,47,62,35), Sparks(15,1,68,90,Silver,25)),
        new(5610, "Отражение", Art, Glow(80,40,9,Milk,.46), Water(66,53,25,24,Silver,40), Gleam(79,52,88,13), Dust(61,2,38,52,Milk,16)),
        new(5611, "Алые маки", Nature, Petals(-5,47,105,56,Red,42,-1.7), Stars(3,0,80,28,Milk,34), Fog(-1,37,85,19,Silver), Glow(68,40,17,Milk,.21)),
        new(5612, "Тушь и снег", Legend, Fog(-10,14,90,39,0x353544,1.3), Fog(19,54,93,26,Milk,-1.2), Petals(20,33,81,48,0x9a2327,15,2.1), Snow(2,1,93,72,37)),
        new(5613, "Сингулярность", Cosmos, Orbit(50,53,24,3.8,0x80bfff,-.18), Stars(0,0,100,100,Ice,57), Glow(52,36,13,0x7ab8ff,.45), Gleam(42,59,64,50,Milk,.77)),
        new(5614, "Лаванда", Nature, Stars(0,0,100,66,0xeae3ff,63), Dust(1,63,100,36,0xc0a1ff,53,.81), Fog(-13,50,124,23,0xbfb1eb,.7)),
        new(5615, "Равновесие", Art, Orbit(50,54,34,32,0xffe6c6,.15), Fog(-3,68,108,31,0xffe4c4), Dust(6,5,85,77,0xffe2aa,27)),
        new(5616, "Небесный свод", Cosmos, Gleam(23,100,50,88,Gold), Glow(49,87,9,Gold), Stars(13,1,85,58,Gold,54), Fog(10,26,59,27,0xd3a773)),
        new(5617, "Пыльца", Anime, Rays(39,3,53,95,0xffc7aa), Glow(53,45,11,0xffdaae,.42), Dust(5,1,89,99,Milk,61,.64)),
        new(5618, "Красный клён", Nature, Petals(-5,5,49,94,0xec1632,23,1.26), Petals(55,18,51,84,0xbd111e,28,-1.23), Fog(9,24,52,34,0xffe3bf), Spray(62,84,7,15,Milk)),
        new(5619, "Спектр", Anime, Glow(33,34,7,0x74eaff,.42), Glow(62,82,8,0xff87a0,.45), Gleam(56,73,71,88,0xffd186), Dust(8,3,85,95,0xb6cbff,21)),
        new(5620, "Капюшон", Anime, Gleam(43,54,70,25,0xff92cc), Glow(62,46,9,0x80ecff,.48), Petals(7,-2,99,93,0xaf8ed6,16,-.52)),
        new(5621, "За лезвием", Anime, Gleam(40,78,40,4,0xffffff,.72), Dust(2,5,96,88,Milk,41), Fog(60,43,59,54,Milk)),
        new(5622, "Око", Legend, Orbit(49.8,42.4,5.6,9.5,0xa283ff), Glow(49.8,42.4,11,0x9592ff,.37), Sparks(0,48,100,52,0xff733b,64), Fog(9,67,86,17,0x759dff)),
        new(5623, "Новая Земля", Cosmos, Stars(0,0,100,45,0xc4dcff,57), Glow(42,59,13,0xffc78d,.34), Fog(0,30,57,23,0xcfb6cf,.76), Water(34,63,20,37,0xffdaae,59), Water(53,64,37,10,Ice,26)),
        new(5624, "Две стихии", Anime, Gleam(13,40,24,11), Dust(0,0,41,95,0xfdf4df,25), Sparks(64,5,34,96,Milk,35), Fog(68,7,44,77,0x9b9ba8,.8)),
        new(5625, "Просвет", Nature, Rays(61,14,43,73,Milk), Fog(-2,1,111,28,0xaaaaba), Water(11,70,78,12,Milk,67), Tide(2,91,92,76,Silver)),
        new(5626, "Листопад", Pets, Petals(1,2,64,96,0xea9233,16,-.7), Rays(89,0,58,63,0xffd39b), Dust(3,3,96,83,0xffedb6,33)),
        new(5627, "Экскалибур", Legend, Gleam(49,66,59,19), Glow(56,35,6,0xffde81), Rays(5,0,36,79,0xffebaa), Dust(16,16,75,63,Gold,42)),
        new(5628, "Дальний свет", Cosmos, Stars(1,1,62,80,0xd2ddff,64), Gleam(50,49,83,93,Ice,.63), Glow(44,55,7,0x8493fc,.4)),
        new(5629, "Пагода", City, Fog(40,24,77,59,0xdce9ee,-.65), Rain(-.11,65), Petals(3,36,87,61,0x8eaa6b,13)),
        new(5630, "Страж", Legend, Gleam(14,2,34,64,Ice), Sparks(0,41,15,56,Gold,16), Sparks(82,58,17,40,Gold,13), Dust(17,3,79,81,Silver,24)),
        new(5631, "Айсберг", Nature, Snow(0,0,100,79,64), Fog(-5,25,106,38,0xe3efff), Water(7,79,82,21,0xc1e4ff,52)),
        new(5632, "Поединок", Legend, Petals(-3,27,105,71,0xbc2426,40,2.2), Sparks(14,28,39,50,Gold,27), Glow(24,56,17,0xffd279,.42), Gleam(29,36,36,19,Milk)),
        new(5633, "Апрель", Nature, Petals(4,-3,94,103,0xffccd8,37,-.81), Glow(43,61,10,Milk), Dust(1,9,96,90,0xffedd7,27)),
        new(5634, "У врат", Legend, Fog(-6,59,111,37,0x8597ae), Dust(5,6,91,90,Silver,42), Snow(3,0,92,92,32)),
        new(5635, "Лазурь", Nature, Fog(-11,20,105,44,Milk,1.32), Fog(23,50,89,27,Ice,-.66), Water(0,81,100,19,0xaefbff,73), Gleam(53,33,93,12,Milk,.35)),
        new(5636, "Шато", City, Fog(-7,-8,114,52,0x9cabbe), Rain(-.18,68), Petals(1,24,99,68,0x915938,12)),
        new(5637, "Долина", Nature, Rays(53,16,33,82,0xffec6a), Fog(5,17,88,24,Milk), Dust(1,18,98,73,Gold,36,1.3)),
        new(5638, "Мон-Сен-Мишель", City, Fog(-7,38,114,36,0xc4d1f6), Glow(46,45,13,0xffd8be,.23), Water(39,84,26,16,Ice,24), Dust(2,62,94,31,Milk,17)),
        new(5639, "Млечный путь", Cosmos, Stars(1,2,97,96,0xd5ccff,79), Fog(-9,6,110,42,0x8690c0,1.35), Fog(3,38,106,42,0xa898ce,-1.02), Gleam(82,31,64,59,Ice,.54)),
        new(5640, "Странник", Anime, Fog(-1,36,71,48,0xe9dabc), Petals(-8,4,108,95,0xb78764,24,1.55), Gleam(82,88,93,67,Milk))
    ]);

    internal static WallpaperInfo Default { get; } = All.Single(x=>x.Id == 5623);
}
