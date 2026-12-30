// SPDX-License-Identifier: GPL-3.0-or-later
using PlanetsmithLocalWeather;

// Reconstruct the two inputs to the local maximum before resolving the eye.
// The second everyday estimate removes the effect of storm clouds on breezes.
internal static class Exposure
{
    internal static void Write(string path, AtmosphereWorld world, AtmosphereStorms storms,
        AtmospherePlace place, AtmosphereLocalWind local, WeatherMoment[] hours, int firstYear = 0)
    {
        const int yearHours = AtmosphereSystems.YearHours;
        var systems = world.PreviewSystems();
        using var file = new StreamWriter(path);
        file.WriteLine("hour,seasonal,systems,regional,everyday,under_cloud,storm,final,resolved,in_typhoon,id,distance_deg");
        for (int y = firstYear; y < firstYear + hours.Length / yearHours; y++)
        {
            var site = AtmosphereWeather.Year(systems, place, y);
            var seasonal = SiteAir.Read(systems, [], place, site.FirstHour, yearHours, background: false);
            var moving = SiteAir.Read(systems, systems.Between(site.FirstHour, site.FirstHour + yearHours),
                place, site.FirstHour, yearHours, background: false);
            var (_, storm) = AtmosphereStormSite.Year(storms.Through(y), place.LongitudeDeg, place.LatitudeDeg, y);
            var here = Direction.At(place.LongitudeDeg, place.LatitudeDeg);
            for (int h = 0; h < yearHours; h++)
            {
                long hour = site.FirstHour + h, tick = hour * AtmosphereStorm.Hour;
                var m = hours[hour - firstYear * yearHours];
                double Local(double cover) => local.At(hour, site.WindMs[h], site.WindFrom[h], cover, site.UsualC[h]).Ms;
                double everyday = Local(site.Sky.Cover[h]), cloud = Local(m.Cover);
                if (Math.Abs(Math.Max(cloud, storm[h]) - m.LocalMs) > 1e-4 ||
                    m.InTyphoon != (m.Passage != null) || !double.IsFinite(cloud + everyday + storm[h] + m.LocalMs))
                    throw new InvalidDataException($"Wind mismatch at {hour}");
                double? distance = m.Passage is { } p ? AtmosphereStorm.Distance(p.Storm.CentreAt(tick), here) : null;
                file.WriteLine($"{hour},{seasonal.WindMs[h]},{moving.WindMs[h]},{site.WindMs[h]},{everyday},{cloud},{storm[h]},{m.LocalMs:R},{m.Resolve(tick).LocalMs:R},{(m.InTyphoon ? 1 : 0)},{m.Passage?.Id},{distance}");
            }
        }
    }
}
