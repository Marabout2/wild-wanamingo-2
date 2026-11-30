#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Content.IntegrationTests.Fixtures;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.IntegrationTests.Tests._WW;

/// <summary>
/// 2026-11-29 code audit: about 150 locale keys used by ported prototypes had never been ported, so players saw raw
/// keys (<c>id-card-access-level-80s</c>, <c>materials-scrap-steel</c>...). Every string data field on an F14
/// prototype, or on a component of an F14 entity, that looks like a locale key has to resolve.
/// </summary>
public sealed partial class LocaleKeysTest : GameTest
{
    // Three or more lowercase words joined by hyphens: "id-card-access-level-ncr" is a key, "walkie-talkie" is a name.
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+){2,}$")]
    private static partial Regex KeyLike();

    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Test]
    public async Task F14LocaleKeysResolve()
    {
        var server = Pair.Server;
        var protoMan = server.ProtoMan;
        var loc = server.ResolveDependency<ILocalizationManager>();
        var missing = new SortedSet<string>();

        void Check(object obj, string owner)
        {
            for (var type = obj.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (var member in type.GetFields(Members | BindingFlags.DeclaredOnly).Cast<MemberInfo>()
                             .Concat(type.GetProperties(Members | BindingFlags.DeclaredOnly)))
                {
                    if (member.GetCustomAttribute<DataFieldAttribute>() == null)
                        continue;

                    var value = member switch
                    {
                        FieldInfo f => f.GetValue(obj),
                        PropertyInfo p when p.GetIndexParameters().Length == 0 => p.GetValue(obj),
                        _ => null,
                    };

                    var key = value switch
                    {
                        string s => s,
                        LocId id => id.Id,
                        _ => null,
                    };

                    if (key != null && KeyLike().IsMatch(key) && !loc.HasString(key))
                        missing.Add($"{owner}.{member.Name}: {key}");
                }
            }
        }

        await server.WaitAssertion(() =>
        {
            foreach (var kind in protoMan.EnumeratePrototypeKinds())
            {
                foreach (var proto in protoMan.EnumeratePrototypes(kind))
                {
                    if (!proto.ID.StartsWith("F14"))
                        continue;

                    if (proto is EntityPrototype ent)
                    {
                        foreach (var (name, entry) in ent.Components)
                        {
                            Check(entry.Component, $"{ent.ID}/{name}");
                        }

                        continue;
                    }

                    Check(proto, $"{kind.Name}:{proto.ID}");
                }
            }

            Assert.That(missing, Is.Empty, "locale keys with no string:\n" + string.Join("\n", missing));
        });
    }
}
