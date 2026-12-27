window.BENCHMARK_DATA = {
  "lastUpdate": 1798352188322,
  "repoUrl": "https://github.com/Chris-Wolfgang/ETL-Json",
  "entries": {
    "Mutation score": [
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "a5845d1f42527fe7a95acf91780736ec556d1d0a",
          "message": "ci(release): gate the release on SourceLink symbol integrity (#439)\n\n* ci(release): gate the release on SourceLink symbol integrity\n\nAdds the two release-time SourceLink jobs from the ETL-SqlBulkCopy pilot, so a\nmis-packed or un-ingested symbol package fails the release instead of reaching\nconsumers as a silently broken debugging experience.\n\nsourcelink-snupkg (pre-publish, blocking) derives the expected TFM set from the\nruntime .nupkg -- every lib/<tfm>/ shipping the assembly must have a matching PDB\nin the .snupkg -- and checks each PDB is portable. Added to publish-nuget's needs,\nso a failure stops the push to NuGet rather than being found afterwards. Merely\nasserting \"at least one PDB exists\", as Etl-DbClient's original does, passes while\na single TFM is silently missing its symbols.\n\nsourcelink-symbol-server-smoke (post-publish) polls nuget.org's SSQP endpoint with\ndotnet-symbol for up to 30 minutes. Terminal job: it does not gate artifact attach,\nso slow ingestion cannot hold up the release assets.\n\ndotnet-symbol is pinned in .config/dotnet-tools.json rather than installed\nunversioned, and invoked as `dotnet dotnet-symbol` -- `dotnet tool restore`\ninstalls into the manifest and does NOT put the tool on PATH.\n\nNo emitted shell expression contains a backslash: the awk field form is used\ndeliberately, after a sed backreference lost its escape and wrote a 0x01 control\ncharacter into a workflow during the pilot.\n\nBoth files are protected, so this stays homogeneous for the guard. Verified: the\nworkflow parses and the needs wiring reads back as intended; the manifest parses\nas JSON.\n\nCo-Authored-By: Claude Opus 5 <noreply@anthropic.com>\n\n* ci(release): make the SourceLink jobs package-agnostic and identical fleet-wide\n\nDerives the expected symbol set from the package contents instead of a\nhard-coded package name: each lib/<tfm>/<assembly>.dll in the runtime .nupkg\nmust have a matching .pdb in the .snupkg, compared as <tfm>/<assembly> pairs.\n\nTwo reasons. It handles a repo that ships more than one package with no change,\nwhich ETL-Abstractions needs (it ships four). And with the package name gone the\ntwo job bodies are byte-identical in every repo -- verified by hashing them\nacross all six, which yields a single distinct body -- so the jobs are now\ncopy-paste uniform and trivial to keep in sync or fold into the template later.\n\nAlso strictly more thorough than the previous form: it checks every shipped\nassembly, not just the one named package, and the portable-PDB magic check now\ncovers every .pdb in the .snupkg rather than one filename.\n\nVerified on real packages: the pair form reports 8 expected and 8 present for a\nhealthy package with nothing missing.\n\nCo-Authored-By: Claude Opus 5 <noreply@anthropic.com>\n\n* ci(release): fix actionlint findings and probe every shipped package\n\nTwo fixes, both found after the first push.\n\nactionlint failed on all seven PRs, same root cause: shellcheck flagged the\nresult-reporting lines with SC2086 (unquoted $missing / $expected / $actual) and\nSC2116 (the useless `$(echo ...)` used to squash newlines onto one line). They\nnow echo the quoted variables directly over several lines, which is both\nlint-clean and easier to read in a log. Reproduced locally with actionlint 1.7.12\n-- CI's pinned version -- plus shellcheck 0.10.0, since actionlint only runs the\nshellcheck rules when shellcheck is on PATH; without it the workflow lints clean\nand the failure is invisible.\n\nThe post-publish smoke probed only ONE package and picked the lexicographically\nlast DLL, which my comment wrongly described as \"the newest TFM\" (sorting puts\nnetstandard2.0 last, not net10.0). It now collects one probe DLL per shipped\npackage and requires every one to be served, which matters because symbol\ningestion is per symbol package -- a repo shipping four packages had three of\nthem unverified. All packages share a single 30-minute budget rather than one\neach, so adding packages does not multiply worst-case wall clock. The output\ndirectory is emptied before each probe: otherwise a PDB fetched for an earlier\npackage would make the check pass for every package after it.\n\nThe TFM of the probe DLL is irrelevant -- the symbol server is queried by the\nsignature embedded in the assembly -- so the comment now says that instead of\nclaiming a preference it was not implementing.\n\nVerified: actionlint + shellcheck clean in all seven repos, YAML parses, and the\ntwo job bodies still hash to a single distinct body across all seven.\n\nCo-Authored-By: Claude Opus 5 <noreply@anthropic.com>\n\n---------\n\nCo-authored-by: Claude Opus 5 <noreply@anthropic.com>",
          "timestamp": "2026-09-25T23:07:52Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/a5845d1f42527fe7a95acf91780736ec556d1d0a"
        },
        "date": 1790490076591,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score",
            "value": 50.08,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "a5845d1f42527fe7a95acf91780736ec556d1d0a",
          "message": "ci(release): gate the release on SourceLink symbol integrity (#439)\n\n* ci(release): gate the release on SourceLink symbol integrity\n\nAdds the two release-time SourceLink jobs from the ETL-SqlBulkCopy pilot, so a\nmis-packed or un-ingested symbol package fails the release instead of reaching\nconsumers as a silently broken debugging experience.\n\nsourcelink-snupkg (pre-publish, blocking) derives the expected TFM set from the\nruntime .nupkg -- every lib/<tfm>/ shipping the assembly must have a matching PDB\nin the .snupkg -- and checks each PDB is portable. Added to publish-nuget's needs,\nso a failure stops the push to NuGet rather than being found afterwards. Merely\nasserting \"at least one PDB exists\", as Etl-DbClient's original does, passes while\na single TFM is silently missing its symbols.\n\nsourcelink-symbol-server-smoke (post-publish) polls nuget.org's SSQP endpoint with\ndotnet-symbol for up to 30 minutes. Terminal job: it does not gate artifact attach,\nso slow ingestion cannot hold up the release assets.\n\ndotnet-symbol is pinned in .config/dotnet-tools.json rather than installed\nunversioned, and invoked as `dotnet dotnet-symbol` -- `dotnet tool restore`\ninstalls into the manifest and does NOT put the tool on PATH.\n\nNo emitted shell expression contains a backslash: the awk field form is used\ndeliberately, after a sed backreference lost its escape and wrote a 0x01 control\ncharacter into a workflow during the pilot.\n\nBoth files are protected, so this stays homogeneous for the guard. Verified: the\nworkflow parses and the needs wiring reads back as intended; the manifest parses\nas JSON.\n\nCo-Authored-By: Claude Opus 5 <noreply@anthropic.com>\n\n* ci(release): make the SourceLink jobs package-agnostic and identical fleet-wide\n\nDerives the expected symbol set from the package contents instead of a\nhard-coded package name: each lib/<tfm>/<assembly>.dll in the runtime .nupkg\nmust have a matching .pdb in the .snupkg, compared as <tfm>/<assembly> pairs.\n\nTwo reasons. It handles a repo that ships more than one package with no change,\nwhich ETL-Abstractions needs (it ships four). And with the package name gone the\ntwo job bodies are byte-identical in every repo -- verified by hashing them\nacross all six, which yields a single distinct body -- so the jobs are now\ncopy-paste uniform and trivial to keep in sync or fold into the template later.\n\nAlso strictly more thorough than the previous form: it checks every shipped\nassembly, not just the one named package, and the portable-PDB magic check now\ncovers every .pdb in the .snupkg rather than one filename.\n\nVerified on real packages: the pair form reports 8 expected and 8 present for a\nhealthy package with nothing missing.\n\nCo-Authored-By: Claude Opus 5 <noreply@anthropic.com>\n\n* ci(release): fix actionlint findings and probe every shipped package\n\nTwo fixes, both found after the first push.\n\nactionlint failed on all seven PRs, same root cause: shellcheck flagged the\nresult-reporting lines with SC2086 (unquoted $missing / $expected / $actual) and\nSC2116 (the useless `$(echo ...)` used to squash newlines onto one line). They\nnow echo the quoted variables directly over several lines, which is both\nlint-clean and easier to read in a log. Reproduced locally with actionlint 1.7.12\n-- CI's pinned version -- plus shellcheck 0.10.0, since actionlint only runs the\nshellcheck rules when shellcheck is on PATH; without it the workflow lints clean\nand the failure is invisible.\n\nThe post-publish smoke probed only ONE package and picked the lexicographically\nlast DLL, which my comment wrongly described as \"the newest TFM\" (sorting puts\nnetstandard2.0 last, not net10.0). It now collects one probe DLL per shipped\npackage and requires every one to be served, which matters because symbol\ningestion is per symbol package -- a repo shipping four packages had three of\nthem unverified. All packages share a single 30-minute budget rather than one\neach, so adding packages does not multiply worst-case wall clock. The output\ndirectory is emptied before each probe: otherwise a PDB fetched for an earlier\npackage would make the check pass for every package after it.\n\nThe TFM of the probe DLL is irrelevant -- the symbol server is queried by the\nsignature embedded in the assembly -- so the comment now says that instead of\nclaiming a preference it was not implementing.\n\nVerified: actionlint + shellcheck clean in all seven repos, YAML parses, and the\ntwo job bodies still hash to a single distinct body across all seven.\n\nCo-Authored-By: Claude Opus 5 <noreply@anthropic.com>\n\n---------\n\nCo-authored-by: Claude Opus 5 <noreply@anthropic.com>",
          "timestamp": "2026-09-25T23:07:52Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/a5845d1f42527fe7a95acf91780736ec556d1d0a"
        },
        "date": 1791101373679,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score",
            "value": 50.08,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "dependabot[bot]",
            "username": "dependabot[bot]",
            "email": "49699333+dependabot[bot]@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "d08ecc2b1f04989987c9758d83ece1ea185443e9",
          "message": "Bump the dotnet-dependencies group with 7 updates (#464)\n\nBumps coverlet.collector from 10.0.1 to 10.1.0\nBumps docfx from 2.80.1 to 2.81.0\nBumps jetbrains.resharper.globaltools from 2026.2.2 to 2026.2.3.1\nBumps Meziantou.Analyzer from 3.0.270 to 3.0.294\nBumps microsoft.cst.devskim.cli from 1.0.90 to 1.0.100\nBumps Roslynator.Analyzers from 5.0.0 to 5.0.1\nBumps SonarAnalyzer.CSharp from 10.34.0.3385 to 10.35.0.4138\n\n---\nupdated-dependencies:\n- dependency-name: coverlet.collector\n  dependency-version: 10.1.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: coverlet.collector\n  dependency-version: 10.1.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: coverlet.collector\n  dependency-version: 10.1.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: docfx\n  dependency-version: 2.81.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: jetbrains.resharper.globaltools\n  dependency-version: 2026.2.3.1\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Meziantou.Analyzer\n  dependency-version: 3.0.294\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: microsoft.cst.devskim.cli\n  dependency-version: 1.0.100\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Roslynator.Analyzers\n  dependency-version: 5.0.1\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: SonarAnalyzer.CSharp\n  dependency-version: 10.35.0.4138\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n...\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>\nCo-authored-by: Chris Wolfgang <210299580+Chris-Wolfgang@users.noreply.github.com>",
          "timestamp": "2026-10-10T22:58:51Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/d08ecc2b1f04989987c9758d83ece1ea185443e9"
        },
        "date": 1791699712571,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score",
            "value": 50.08,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "87a1caab7edc0d29e556cab60b023a158b0003d7",
          "message": "fix(scripts): security-alerts updates the open summary issue instead of filing a new one (#490)\n\nGet-TrackedIssues keyed each marker to the LAST issue in the listing. The REST\nissues listing (state=all) is newest first, so with a closed old summary and an\nopen newer one the map kept the CLOSED issue, and every weekly run filed a\nduplicate summary issue. Prefer the OPEN issue for a marker, and between two of\nthe same state the higher number. Port of Chris-Wolfgang/repo-template#719.\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-10-15T13:31:24Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/87a1caab7edc0d29e556cab60b023a158b0003d7"
        },
        "date": 1792304525108,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score",
            "value": 50.08,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "164c149daf2c8d5d347eaa5d6184de54c38ec49e",
          "message": "ci(pr): coverage step names carry no percentage (#564)\n\nThe coverage steps are now just 'Enforce coverage thresholds' and the\nStage 1 summary line says 'coverage gate'; the values live only in the\nenv block (CODECOV_MINIMUM / CODECOV_TEST_MINIMUM), so changing a\nthreshold never means renaming a step. Step names are not required-check\ncontexts (job names are), so the ruleset is unaffected.\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-11-08T03:24:06Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/164c149daf2c8d5d347eaa5d6184de54c38ec49e"
        },
        "date": 1794141828263,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score",
            "value": 55.73,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "3656d0c6db8800d01f4fb4d4b1b289342b38826d",
          "message": "build: pin the .NET SDK to the 10.0 major in global.json (#582)\n\nUbuntu runner image 20261111.196 preinstalls SDK 11.0.100. Without a\nglobal.json the build takes the newest installed SDK, so Linux and Windows\ncan compile with different SDKs (cross-OS reproducible-build mismatch seen on\nEtl-DbClient main 07871c1). Pin the 10.0 major with latestFeature roll-forward,\nas the fleet reproducible-builds standard specifies.\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-11-14T12:51:52Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/3656d0c6db8800d01f4fb4d4b1b289342b38826d"
        },
        "date": 1794749095140,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 58.48,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "f8d93a95005cd8a98a8741a731ff6a247645f0f7",
          "message": "fix: JsonMultiStreamExtractor names the index of a null JsonNamedStream entry (#619)\n\nA null entry in a caller-supplied IEnumerable<JsonNamedStream> threw a\nNullReferenceException at source.Name (code scanning alert 869,\nInspectCode PossibleNullReferenceException). It now throws an\nInvalidOperationException naming the index, like a null stream does.\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-11-20T23:16:09Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/f8d93a95005cd8a98a8741a731ff6a247645f0f7"
        },
        "date": 1795356007641,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 60.76,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "a98bef4558feef0c4fcd5ab612bccffcb3448f30",
          "message": "build: target net11.0 in the library and test projects (#579, 2/2) (#655)\n\n* build: target net11.0 in the library and test projects (#579, 2/2)\n\nAppends net11.0 to the TargetFrameworks line of the library, unit\ntests and integration tests (kept on one line), lets CsCheck restore\nfor net11.0 as well, moves global.json to SDK 11.0.100 (latestFeature\ncannot cross majors), updates the README, CONTRIBUTING, docfx and\nCopilot framework lists, and adds a changelog fragment.\n\nCloses #579\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>\n\n* test: expect FileStream.IsAsync false on Unix from .NET 11 (#579)\n\n.NET 11 changed FileStream/SafeFileHandle.IsAsync on Unix to report\nO_NONBLOCK, which a regular file never has, so a file opened with\nFileOptions.Asynchronous reads IsAsync == false there (documented\nbreaking change, dotnet/runtime#125220). Stage 1 and Stage 4 failed\nFileStreams_OpenRead_opens_the_file_for_asynchronous_io on net11.0 only.\nThe test now expects true on Windows and on every earlier TFM.\n\nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>\n\n---------\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-11-28T15:00:16Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/a98bef4558feef0c4fcd5ab612bccffcb3448f30"
        },
        "date": 1795933096729,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 63.97,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "10654a4ec27534f3a5c6fb24a3179d8a807c12c0",
          "message": "test: pin the JsonArrayElementReader root-token message (#441) (#665)\n\nReads a non-array document from a stream that can neither seek nor\nreport a position, which pins both the message and the choice of the\nelement-wise path for such a stream.\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-11-30T15:33:18Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/10654a4ec27534f3a5c6fb24a3179d8a807c12c0"
        },
        "date": 1796059299573,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 87.79,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "d34f3e5a41295fa6c01bd3992cbd09ef26e820dc",
          "message": "refactor: pass options straight through in the EtlPipeline JSON extensions (#441) (#678)\n\nEach stage's (stream, options) constructor already takes null options and\ndoes exactly what the single-argument constructor does, so the\n'options is null ? new X(stream) : new X(stream, options)' branches go\n(6 surviving Conditional mutants). The path/stream null guards duplicate\nthe constructor's own guard (same exception, same parameter name), so they\nget a 'Stryker disable once Statement,Block' equivalence comment\n(8 surviving Statement mutants).\n\nRefs #441\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-05T17:30:18Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/d34f3e5a41295fa6c01bd3992cbd09ef26e820dc"
        },
        "date": 1796537855085,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 94.25,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "Chris Wolfgang",
            "username": "Chris-Wolfgang",
            "email": "210299580+Chris-Wolfgang@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "1547abee7e4e343088b2cded44ec9f14c41042fc",
          "message": "build(deps): bump System.Text.Json and Microsoft.Bcl.AsyncInterfaces to 11.0.1 (supersedes #696) (#697)\n\nIncludes both bumps from #696 (src, Tests.Unit, Tests.Integration) and\nalso bumps Microsoft.Bcl.AsyncInterfaces in Tests.Docs, which #696 missed:\nthat left Tests.Docs at 11.0.0 while src pulls 11.0.1, the NU1605 package\ndowngrade that failed #696's restore in Stage 1/4/5, CodeQL, InspectCode,\nStryker and the license audit.\n\nCo-authored-by: Claude Opus 5.5 <noreply@anthropic.com>",
          "timestamp": "2026-12-12T16:43:01Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/1547abee7e4e343088b2cded44ec9f14c41042fc"
        },
        "date": 1797142549335,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 100,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "dependabot[bot]",
            "username": "dependabot[bot]",
            "email": "49699333+dependabot[bot]@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "fffbcfef53e520d260c4f7623d432cc508b14a35",
          "message": "Bump Meziantou.Analyzer and 7 others (#706)\n\nBumps Meziantou.Analyzer from 3.0.344 to 3.0.357\nBumps Microsoft.CodeAnalysis.CSharp from 5.12.0 to 5.13.0\nBumps Microsoft.Extensions.Logging.Abstractions from 11.0.0 to 11.0.1\nBumps Microsoft.Extensions.Logging.Console from 11.0.0 to 11.0.1\nBumps Microsoft.NET.Test.Sdk from 18.12.0 to 18.13.0\nBumps Microsoft.VisualStudio.Threading.Analyzers from 18.12.1 to 18.13.4\nBumps nuget-license from 4.0.19 to 4.0.21\nBumps Roslynator.Analyzers from 5.0.1 to 5.1.0\n\n---\nupdated-dependencies:\n- dependency-name: Meziantou.Analyzer\n  dependency-version: 3.0.357\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.CodeAnalysis.CSharp\n  dependency-version: 5.13.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.CodeAnalysis.CSharp\n  dependency-version: 5.13.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.Extensions.Logging.Abstractions\n  dependency-version: 11.0.1\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.Extensions.Logging.Abstractions\n  dependency-version: 11.0.1\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.Extensions.Logging.Console\n  dependency-version: 11.0.1\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.NET.Test.Sdk\n  dependency-version: 18.13.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.NET.Test.Sdk\n  dependency-version: 18.13.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: Microsoft.VisualStudio.Threading.Analyzers\n  dependency-version: 18.13.4\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: nuget-license\n  dependency-version: 4.0.21\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Roslynator.Analyzers\n  dependency-version: 5.1.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n...\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>\nCo-authored-by: Chris Wolfgang <210299580+Chris-Wolfgang@users.noreply.github.com>",
          "timestamp": "2026-12-17T03:25:53Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/fffbcfef53e520d260c4f7623d432cc508b14a35"
        },
        "date": 1797747404084,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 100,
            "unit": "%"
          }
        ]
      },
      {
        "commit": {
          "author": {
            "name": "dependabot[bot]",
            "username": "dependabot[bot]",
            "email": "49699333+dependabot[bot]@users.noreply.github.com"
          },
          "committer": {
            "name": "GitHub",
            "username": "web-flow",
            "email": "noreply@github.com"
          },
          "id": "bb7e51d0f3b08bffbdb4a933322323116de464c1",
          "message": "Bump the dotnet-dependencies group with 7 updates (#773)\n\nBumps dotnet-symbol from 10.0.750501 to 11.0.756701\nBumps jetbrains.resharper.globaltools from 2026.3.1 to 2026.3.2\nBumps Meziantou.Analyzer from 3.0.357 to 3.0.359\nBumps Wolfgang.Etl.Abstractions from 0.29.0 to 0.30.0\nBumps Wolfgang.Etl.ErrorPolicies from 0.29.0 to 0.30.0\nBumps Wolfgang.Etl.TestKit from 0.29.0 to 0.30.0\nBumps Wolfgang.Etl.TestKit.Xunit from 0.29.0 to 0.30.0\n\n---\nupdated-dependencies:\n- dependency-name: dotnet-symbol\n  dependency-version: 11.0.756701\n  dependency-type: direct:production\n  update-type: version-update:semver-major\n  dependency-group: dotnet-dependencies\n- dependency-name: jetbrains.resharper.globaltools\n  dependency-version: 2026.3.2\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Meziantou.Analyzer\n  dependency-version: 3.0.359\n  dependency-type: direct:production\n  update-type: version-update:semver-patch\n  dependency-group: dotnet-dependencies\n- dependency-name: Wolfgang.Etl.Abstractions\n  dependency-version: 0.30.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: Wolfgang.Etl.ErrorPolicies\n  dependency-version: 0.30.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: Wolfgang.Etl.TestKit\n  dependency-version: 0.30.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n- dependency-name: Wolfgang.Etl.TestKit.Xunit\n  dependency-version: 0.30.0\n  dependency-type: direct:production\n  update-type: version-update:semver-minor\n  dependency-group: dotnet-dependencies\n...\n\nSigned-off-by: dependabot[bot] <support@github.com>\nCo-authored-by: dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>\nCo-authored-by: Chris Wolfgang <210299580+Chris-Wolfgang@users.noreply.github.com>",
          "timestamp": "2026-12-24T02:19:07Z",
          "url": "https://github.com/Chris-Wolfgang/ETL-Json/commit/bb7e51d0f3b08bffbdb4a933322323116de464c1"
        },
        "date": 1798352181399,
        "tool": "customBiggerIsBetter",
        "benches": [
          {
            "name": "Mutation score (tests/Wolfgang.Etl.Json.Tests.Unit)",
            "value": 100,
            "unit": "%"
          }
        ]
      }
    ]
  }
}