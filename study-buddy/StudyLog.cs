using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

[DataContract]
internal sealed class DayPlan
{
    [DataMember] public int Minutes;
    [DataMember] public string Start;
    [DataMember] public string Focus;
}

[DataContract]
internal sealed class StudyLog
{
    [DataMember] public int WeeklyTargetMinutes;
    [DataMember] public DayPlan[] Routine;
    [DataMember] public Dictionary<string, long> DayTicks;

    internal StudyLog()
    {
        Routine = new DayPlan[7];
        DayTicks = new Dictionary<string, long>();
        Normalize();
    }

    internal void Normalize()
    {
        WeeklyTargetMinutes = Math.Max(0, Math.Min(7 * 1440, WeeklyTargetMinutes));
        if (Routine == null || Routine.Length != 7) Array.Resize(ref Routine, 7);
        for (int i = 0; i < Routine.Length; i++)
        {
            if (Routine[i] == null) Routine[i] = new DayPlan();
            Routine[i].Minutes = Math.Max(0, Math.Min(1440, Routine[i].Minutes));
        }
        if (DayTicks == null) DayTicks = new Dictionary<string, long>();
    }

    internal static int DayIndex(DateTime localDay)
    {
        return ((int)localDay.DayOfWeek + 6) % 7;
    }

    internal void Record(DateTimeOffset start, DateTimeOffset end, TimeZoneInfo zone)
    {
        while (start < end)
        {
            DateTime localDay = TimeZoneInfo.ConvertTime(start, zone).Date;
            DateTime nextMidnight = localDay.AddDays(1);
            while (zone.IsInvalidTime(nextMidnight)) nextMidnight = nextMidnight.AddMinutes(1);
            TimeSpan offset = zone.GetUtcOffset(nextMidnight);
            if (zone.IsAmbiguousTime(nextMidnight))
            {
                var offsets = zone.GetAmbiguousTimeOffsets(nextMidnight);
                offset = offsets[0] > offsets[1] ? offsets[0] : offsets[1];
            }
            var boundary = new DateTimeOffset(nextMidnight, offset);
            var partEnd = boundary > start && boundary < end ? boundary : end;
            DayTicks[DateKey(localDay)] = GetDayTicks(localDay) + (partEnd - start).Ticks;
            start = partEnd;
        }
    }

    internal long GetDayTicks(DateTime day)
    {
        long ticks;
        return DayTicks.TryGetValue(DateKey(day), out ticks) ? Math.Max(0, ticks) : 0;
    }

    internal long GetWeekTicks(DateTime day)
    {
        DateTime monday = day.Date.AddDays(-DayIndex(day));
        long week = 0;
        for (int dayOfWeek = 0; dayOfWeek < 7; dayOfWeek++)
            week += GetDayTicks(monday.AddDays(dayOfWeek));
        return week;
    }

    internal long AllTimeTicks()
    {
        long total = 0;
        foreach (long ticks in DayTicks.Values) total += Math.Max(0, ticks);
        return total;
    }

    internal double CompletionPercent(long weekTicks)
    {
        return WeeklyTargetMinutes <= 0 ? 0 : 100.0 * weekTicks / TimeSpan.FromMinutes(WeeklyTargetMinutes).Ticks;
    }

    private static string DateKey(DateTime day)
    {
        return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}

internal sealed class StudyStorage
{
    private readonly string path;
    private readonly DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(StudyLog));

    internal StudyStorage(string path)
    {
        this.path = path;
    }

    internal string MascotPath { get { return Path.Combine(Path.GetDirectoryName(path), "mascot.png"); } }

    internal StudyLog Load(out bool recovered)
    {
        recovered = false;
        if (!File.Exists(path) && !File.Exists(path + ".bak")) return new StudyLog();
        try { return Read(path); }
        catch (Exception error)
        {
            if (!IsFileError(error)) throw;
            recovered = true;
            try { return Read(path + ".bak"); }
            catch (Exception backupError)
            {
                if (!IsFileError(backupError)) throw;
                return new StudyLog();
            }
        }
    }

    internal void Save(StudyLog data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string pending = path + ".tmp";
        using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            serializer.WriteObject(stream, data);
            stream.Flush(true);
        }
        if (File.Exists(path)) File.Replace(pending, path, path + ".bak");
        else File.Move(pending, path);
    }

    private StudyLog Read(string source)
    {
        using (var stream = File.OpenRead(source))
        {
            var data = serializer.ReadObject(stream) as StudyLog;
            if (data == null) throw new SerializationException("Missing study data.");
            data.Normalize();
            return data;
        }
    }

    private static bool IsFileError(Exception error)
    {
        return error is IOException || error is UnauthorizedAccessException ||
            error is SerializationException || error is System.Xml.XmlException;
    }
}
