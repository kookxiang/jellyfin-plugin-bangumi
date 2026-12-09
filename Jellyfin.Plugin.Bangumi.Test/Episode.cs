using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Bangumi.Configuration;
using Jellyfin.Plugin.Bangumi.Providers;
using Jellyfin.Plugin.Bangumi.Test.Util;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Jellyfin.Plugin.Bangumi.Test;

[TestClass]
public class Episode
{
    private readonly Bangumi.Plugin _plugin = ServiceLocator.GetService<Bangumi.Plugin>();
    private readonly EpisodeProvider _provider = ServiceLocator.GetService<EpisodeProvider>();
    private readonly ILibraryManager _libraryManager = ServiceLocator.GetService<ILibraryManager>();

    private readonly IMediaSourceManager _mediaSourceManager = ServiceLocator.GetService<IMediaSourceManager>();

    private readonly CancellationToken _token = new();

    [TestMethod]
    public void ProviderInfo()
    {
        Assert.AreEqual(_provider.Name, Constants.ProviderName);
        Assert.IsTrue(_provider.Order < 0);
    }

    [DataTestMethod]
    [DataRow(EpisodeParserType.Basic)]
    [DataRow(EpisodeParserType.AnitomySharp)]
    [DataRow(EpisodeParserType.Torrent)]
    public async Task UntitledEpisodeLeavesTitlesAvailableForLaterProviders(EpisodeParserType parser)
    {
        var previousParser = _plugin.Configuration.EpisodeParser;
        try
        {
            _plugin.Configuration.EpisodeParser = parser;
            var result = await _provider.GetMetadata(new EpisodeInfo
            {
                Path = FakePath.CreateFile("Untitled Series/Untitled Series - 01.mkv"),
                IndexNumber = 1,
                ParentIndexNumber = 1,
                ProviderIds = new() { [Constants.ProviderName] = "1740476" },
                SeriesProviderIds = new() { [Constants.ProviderName] = "698032" },
            }, _token);

            Assert.IsTrue(result.HasMetadata);
            Assert.IsNull(result.Item.Name);
            Assert.IsNull(result.Item.OriginalTitle);
            Assert.AreEqual("1740476", result.Item.ProviderIds[Constants.ProviderName]);
            Assert.AreEqual(1, result.Item.IndexNumber);
            Assert.AreEqual(1, result.Item.ParentIndexNumber);
            Assert.AreEqual(new DateTime(2026, 10, 4), result.Item.PremiereDate);
        }
        finally
        {
            _plugin.Configuration.EpisodeParser = previousParser;
        }
    }

    [TestMethod]
    public async Task EpisodeInfo()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("White Album 2/White Album 2[01][Hi10p_1080p][BDRip][x264_2flac].mkv"),
            ProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "259013" } },
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "69496" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("WHITE ALBUM", episodeData.Item.Name, "should return the right episode title");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("ONE PIECE/海贼王--S21--E1023.MP4"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "975" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(1023, episodeData.Item.IndexNumber, "should return the right episode number");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("ONE PIECE/海贼王--S21--E1026.MP4"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "975" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(1026, episodeData.Item.IndexNumber, "should return the right episode number");
    }

    [TestMethod]
    public async Task EpisodeInfoWithoutId()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("White Album 2/White Album 2[01][Hi10p_1080p][BDRip][x264_2flac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "69496" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("WHITE ALBUM", episodeData.Item.Name, "should return the right episode title");
        Assert.AreEqual(1, episodeData.Item.IndexNumber, "should fix episode index automatically");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("[202204]辉夜大小姐想让我告白-超级浪漫-/[202204]辉夜大小姐想让我告白-超级浪漫- S3/ep01.mp4"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "317613" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(1, episodeData.Item.IndexNumber, "should fix episode index automatically");
    }

    [TestMethod]
    public async Task LargeEpisodeIndex()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("[CONAN][999][1080P][AVC_AAC][CHS_JP](B07242C7).mp4"),
            IndexNumber = 999,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "899" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("迷惑な親切心", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task SpecialEpisodeSupport()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("SPY x FAMILY - 10 [WebRip 1080p HEVC-10bit AAC ASSx2].mkv"),
            IndexNumber = 0,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "329906" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreNotEqual(episodeData.Item.ParentIndexNumber, 0, "episode 10 is not special episode");
        Assert.AreEqual("ドッジボール大作戦", episodeData.Item.Name, "should return the right episode title");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("[Sword Art Online - Alicization -War of Underworld-][00][BDRIP 1920x1080 HEVC-YUV420P10 FLAC].mkv"),
            IndexNumber = 0,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "279457" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(episodeData.Item.ParentIndexNumber, 0, "episode 0 is special episode");
        Assert.AreEqual("リフレクション", episodeData.Item.Name, "should return the right episode title");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("[VCB-Studio] Seitokai Yakuindomo [16][Ma10p_1080p][x265_flac].mkv"),
            IndexNumber = 0,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "39118" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreNotEqual(episodeData.Item.ParentIndexNumber, 0, "should not mark folder as special");
        Assert.AreEqual("167720", episodeData.Item.ProviderIds[Constants.ProviderName], "should return the right episode id");

        FakePath.CreateSeason(_libraryManager, "妄想学生会 OVA");
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("妄想学生会 OVA/[VCB-Studio] Seitokai Yakuindomo [16][Ma10p_1080p][x265_flac].mkv"),
            IndexNumber = 0,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "39118" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(episodeData.Item.ParentIndexNumber, 0, "should mark folder as special");
        Assert.AreEqual("167720", episodeData.Item.ProviderIds[Constants.ProviderName], "should return the right episode id");
    }

    [TestMethod]
    public async Task SpecialEpisodeFromSubFolder()
    {
        FakePath.CreateSeason(_libraryManager, "とある科学の超電磁砲S/Specials");
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("とある科学の超電磁砲S/Specials/01.mkv"),
            IndexNumber = 0,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "51928" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("MMR Ⅲ 〜もっとまるっと超電磁砲Ⅲ〜", episodeData.Item.Name, "should return the right episode title");

        FakePath.CreateSeason(_libraryManager, "Season 1 OVA");
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("Season 1 OVA/Seitokai Yakuindomo [16][Ma10p_1080p][x265_flac].mkv"),
            IndexNumber = 0,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "39118" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("気分は青空 会長はブルー/ハイリスクが気持ちいい/ハイリスクが気持ちいい/桜才・英稜 学園交流会!", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task SpecialEpisodeMetadataFromSubject()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("OVA\\Tonikaku Kawaii: Soushuhen [WebRip 1080p HEVC-10bit AAC ASSx2].mkv"),
            ParentIndexNumber = 0,
            ProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "996668" } },
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "301541" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(0, episodeData.Item.ParentIndexNumber, "this is special episode");
        Assert.AreEqual("総集編 回想", episodeData.Item.Name, "should use subject title as episode title");
    }

    [DataTestMethod]
    [DataRow(EpisodeParserType.Basic, 0, false, 14)]
    [DataRow(EpisodeParserType.Basic, 0, true, 14)]
    [DataRow(EpisodeParserType.Basic, -13, false, 1)]
    [DataRow(EpisodeParserType.Basic, -13, true, 14)]
    [DataRow(EpisodeParserType.Torrent, 0, true, 14)]
    public async Task SingleSpecialEpisodeWithManualIdUsesSubjectMetadata(EpisodeParserType parser, int offset, bool correctIndex, int expectedIndex)
    {
        var oldParser = _plugin.Configuration.EpisodeParser;
        var oldTrust = _plugin.Configuration.TrustExistedBangumiId;
        try
        {
            _plugin.Configuration.EpisodeParser = parser;
            _plugin.Configuration.TrustExistedBangumiId = true;
            var directory = $"seifuku-{parser}-{offset}-{correctIndex}/トニカクカワイイ/OVA";
            FakePath.CreateSeason(_libraryManager, directory);
            FakePath.CreateLocalConfiguration(directory, new Model.LocalConfiguration { Offset = offset, CorrectIndex = correctIndex });
            var episodeData = await _provider.GetMetadata(new EpisodeInfo
            {
                Path = FakePath.CreateFile($"{directory}/[Airota&LoliHouse] Tonikaku Kawaii：Seifuku [WebRip 1080p HEVC-10bit AAC ASSx2].mkv"),
                ProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "1143188" } },
                SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "301541" } }
            }, _token);

            Assert.IsTrue(episodeData.HasMetadata);
            Assert.AreEqual("1143188", episodeData.Item.ProviderIds[Constants.ProviderName]);
            Assert.AreEqual(expectedIndex, episodeData.Item.IndexNumber);
            Assert.AreEqual(0, episodeData.Item.ParentIndexNumber);
            Assert.AreEqual("トニカクカワイイ ～制服～", episodeData.Item.Name);
            Assert.AreEqual("トニカクカワイイ ～制服～", episodeData.Item.OriginalTitle);
            StringAssert.StartsWith(episodeData.Item.Overview, "有栖川家で幸せな新婚生活を送る司とナサ。");
        }
        finally
        {
            _plugin.Configuration.EpisodeParser = oldParser;
            _plugin.Configuration.TrustExistedBangumiId = oldTrust;
        }
    }

    [TestMethod]
    public async Task NonIntegerEpisodeIndexSupport()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("Ore no Imouto ga Konna ni Kawaii Wake ga Nai - 12.5 [BD 1920x1080 x264 FLAC Sub(GB,Big5,Jap)].mkv"),
            IndexNumber = 0,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "5436" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("俺の妹の人生相談がこれで終わるわけがない TRUE ROUTE", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task FixEpisodeIndex()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 1080,
            Path = FakePath.CreateFile("White Album 2/White Album 2[01][Hi10p_1080p][BDRip][x264_2flac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "69496" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(1, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("WHITE ALBUM", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task FixEpisodeIndexWithoutCount()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 1080,
            Path = FakePath.CreateFile("Asobi Asobase/Asobi Asobase [12][Ma10p_1080p][x265_flac_aac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "236020" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(12, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("「ダニエル」「ブラ会議」「メルヘン・バトルロワイヤル」 「紙のみぞ戦争」", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task FixEpisodeIndexWithNumberInName()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Steins;Gate 0/Steins;Gate 0 [23][Ma10p_1080p][x265_flac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "129807" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(23, episodeData.Item.IndexNumber, "should fix episode index automatically");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Log Horizon 2/Log Horizon 2 [08][Ma10p_1080p][x265_flac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "100517" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(8, episodeData.Item.IndexNumber, "should fix episode index automatically");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Kanojo, Okarishimasu/Kanojo, Okarishimasu [07][Ma444-10p_1080p][x265_flac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "296076" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(7, episodeData.Item.IndexNumber, "should fix episode index automatically");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Kakegurui/Kakegurui 賭ケグルイ [Live Action S01] 第02話 (BDRip 1920x1080p x264 10bit AVC FLAC).mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "230953" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(2, episodeData.Item.IndexNumber, "should fix episode index automatically");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Eighty-Six/[AI-Raws] 86 #02 スピアヘッド (BD HEVC 1920x1080 yuv444p10le FLAC)[E56E5DFE].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "302189" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(2, episodeData.Item.IndexNumber, "should fix episode index automatically");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Eighty-Six/[AI-Raws] 86 #22 シン (BD HEVC 1920x1080 yuv444p10le FLAC)[65CA4ED3].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "331887" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(22, episodeData.Item.IndexNumber, "should fix episode index automatically");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Detective Conan/[SBSUB][CONAN][5][WEBRIP][1080P][HEVC_AAC][CHS_CHT_JP](951D8C84).mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "899" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(5, episodeData.Item.IndexNumber, "should fix episode index automatically");
    }

    [TestMethod]
    public async Task FixEpisodeIndexWithBracketsInName()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Date A Live/Date A Live [05(BDBOX Ver.)][Hi10p_1080p][x264_flac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "49131" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(5, episodeData.Item.IndexNumber, "should fix episode index automatically");
    }

    [TestMethod]
    public async Task FixIncorrectEpisodeId()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 1080,
            Path = FakePath.CreateFile("Saki/Saki [01] [Hi10p_720p][BDRip][x264_flac].mkv"),
            ProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "162427" } },
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "1444" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("5168", episodeData.Item.ProviderIds[Constants.ProviderName], "should return the correct episode id");
        Assert.AreEqual("出会い", episodeData.Item.Name, "should return the correct episode title");
        Assert.AreEqual(1, episodeData.Item.IndexNumber, "should fix episode index automatically");
    }

    [TestMethod]
    public async Task FixEpisodeNotFound()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("[VCB-Studio] Princess Lover! OVA [01][Ma10p_720p][x265_ac3].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "8631" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "MetadataResult should not be null");
    }

    [TestMethod]
    public async Task SpecialEpisodeInDifferentSubject()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 1080,
            Path = FakePath.CreateFile("Yahari Ore no Seishun Lovecome wa Machigatte Iru. Zoku/Yahari Ore no Seishun Lovecome wa Machigatte Iru. Zoku [OVA][Ma10p_1080p][x265_flac].mkv"),
            ProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "555794" } },
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "102134" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("きっと、女の子はお砂糖とスパイスと素敵な何かでできている。", episodeData.Item.Name, "should return the correct episode title");
        Assert.AreEqual(1, episodeData.Item.IndexNumber, "should fix episode index automatically");
    }

    [TestMethod]
    public async Task CorrectEpisodeIndex()
    {
        Assert.AreEqual(10,
            await TestEpisodeIndex("White Album 2[01][Hi10p_1080p][BDRip][x264_2flac].mkv", 10, 259022),
            "should use episode index 10 from episode info");
        Assert.AreEqual(10,
            await TestEpisodeIndex("White Album 2[01][Hi10p_1080p][BDRip][x264_2flac].mkv", 10, null),
            "should use episode index 10 from previous");

        _plugin.Configuration.AlwaysReplaceEpisodeNumber = true;
        Assert.AreEqual(1,
            await TestEpisodeIndex("White Album 2[01][Hi10p_1080p][BDRip][x264_2flac].mkv", 10, 259022),
            "forced episode index 1 when AlwaysReplaceEpisodeNumber is true");
        _plugin.Configuration.AlwaysReplaceEpisodeNumber = false;
    }

    private async Task<int?> TestEpisodeIndex(string fileName, int previous, int? episodeId)
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile($"White Album 2/{fileName}"),
            IndexNumber = previous,
            ProviderIds = episodeId == null
                    ? new Dictionary<string, string>()
                    : new Dictionary<string, string> { { Constants.ProviderName, $"{episodeId}" } },
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "69496" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        return episodeData.Item.IndexNumber;
    }

    [TestMethod]
    public async Task GetEpisodeByAnitomySharp()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.AnitomySharp;
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("[VCB-Studio] BEATLESS [Ma10p_1080p]/[VCB-Studio] BEATLESS [05][Ma10p_1080p][x265_flac].mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "227102" } }
        },
            _token);
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(5, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("Tools for outsoucers", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task GetEpisodeByAnitomySharpWithEpisodeNumberAlt()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.AnitomySharp;
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("銀河英雄伝説 Die Neue These 策謀 第3章/Legend of the Galactic Heroes - Die Neue These 12 (48).mkv"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "381842" } }
        },
            _token);
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(48, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("フェザーン占領", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task GetEpisodeByAnitomySharpWithMovieEpisode()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.AnitomySharp;
        _plugin.Configuration.MovieEpisodeDetectionByAnitomySharp = true;

        var filePath = FakePath.CreateFile("少女与战车 这次是真正的安齐奥战！/[VCB-Studio] GIRLS und PANZER Kore ga Hontou no Anzio-sen Desu! [Ma10p_1080p][x265_flac].mkv");
        var baseItem = new MediaBrowser.Controller.Entities.TV.Episode
        {
            Path = filePath
        };
        _libraryManager.CreateItem(baseItem, null);
        var mediaSourceManager = (Mock.MockedMediaSourceManager)_mediaSourceManager;
        mediaSourceManager.SetFileMediaInfo(filePath, 2000 * 1024 * 1024, TimeSpan.FromMinutes(37));

        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = filePath,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "96130" } }
        },
            _token);
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
        _plugin.Configuration.MovieEpisodeDetectionByAnitomySharp = false;
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(1, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("これが本当のアンツィオ戦です!", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task GetEpisodeByAnitomySharpWithProcessMultiSeasonWithConsecutiveIndex()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.AnitomySharp;
        _plugin.Configuration.ProcessMultiSeasonWithConsecutiveIndexByAnitomySharp = true;

        // 如：「機動戦士ガンダム00」分为两季，每季序号均从1开始，但本地文件命名为 1-50
        var filePath = FakePath.CreateFile("機動戦士ガンダム00/[VCB-Studio] Mobile Suit Gundam 00 [30][Ma10p_1080p][x265_flac].mkv");
        var parentPath = Path.GetDirectoryName(filePath);
        var parentFolder = new MediaBrowser.Controller.Entities.Folder
        {
            Path = parentPath,
            Name = Path.GetFileName(parentPath)
        };
        _libraryManager.CreateItem(parentFolder, null);

        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = filePath,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "286" } } //第一季
        },
            _token);
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
        _plugin.Configuration.ProcessMultiSeasonWithConsecutiveIndexByAnitomySharp = false;
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(30, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("故国燃ゆ", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task GetEpisodeByAnitomySharpWithProcessMultiSeasonWithConsecutiveIndex2()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.AnitomySharp;
        _plugin.Configuration.ProcessMultiSeasonWithConsecutiveIndexByAnitomySharp = true;

        // 如：「らんま1/2」分为两季，第二季序号接第一季顺序，但本地文件命名为 1-161
        var filePath = FakePath.CreateFile("乱马/らんま½ 第083話 シャンプーの赤い糸 (1080p x265 Ma10p FLAC).mkv");
        var parentPath = Path.GetDirectoryName(filePath);
        var parentFolder = new MediaBrowser.Controller.Entities.Folder
        {
            Path = parentPath,
            Name = Path.GetFileName(parentPath)
        };
        _libraryManager.CreateItem(parentFolder, null);

        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = filePath,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "2789" } } //第一季
        },
            _token);
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
        _plugin.Configuration.ProcessMultiSeasonWithConsecutiveIndexByAnitomySharp = false;
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(83, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("シャンプーの赤い糸", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task GetEpisodeSeasonByAnitomySharp()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.AnitomySharp;

        var filePath = FakePath.CreateFile("剑来.Sword.Of.Coming.2025.S02.2160p.WEB-DL.H265.AAC/Sword.Of.Coming.2025.S02E01.2160p.WEB-DL.H265.AAC.mp4");
        var parentPath = Path.GetDirectoryName(filePath);
        var parentFolder = new MediaBrowser.Controller.Entities.TV.Series
        {
            Path = parentPath,
            Name = Path.GetFileName(parentPath)
        };
        _libraryManager.CreateItem(parentFolder, null);
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = filePath,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "520300" } }
        },
            _token);
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(2, episodeData.Item.ParentIndexNumber, "should return the right episode season");
    }

    [TestMethod]
    public async Task GetEpisodeSeasonWithUseBangumiRelationChainForEpisodeSeasonNumber()
    {
        _plugin.Configuration.UseBangumiRelationChainForEpisodeSeasonNumber = true;

        var filePath = FakePath.CreateFile("戦姫絶唱シンフォギアXV/E01.mkv");
        var parentPath = Path.GetDirectoryName(filePath);
        var parentFolder = new MediaBrowser.Controller.Entities.TV.Season
        {
            Path = parentPath,
            Name = Path.GetFileName(parentPath)
        };
        _libraryManager.CreateItem(parentFolder, null);

        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 1,
            Path = filePath,
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "170689" } }
        },
            _token);
        _plugin.Configuration.UseBangumiRelationChainForEpisodeSeasonNumber = false;
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(5, episodeData.Item.ParentIndexNumber, "should return the right episode season");
    }


    [TestMethod]
    public async Task EpisodeOffsetSupport()
    {
        FakePath.CreateFile("Kimetsu no Yaiba/Season 2/bangumi.ini", "[Bangumi]\nID=350764\nOffset=26\n");
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Kimetsu no Yaiba/Season 2/[BeanSub&FZSD&LoliHouse] Kimetsu no Yaiba - 27 [WebRip 1080p HEVC-10bit AAC ASSx2].mkv")
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(27, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("炎柱・煉獄杏寿郎", episodeData.Item.Name, "should return the right episode title");

        FakePath.CreateFile("Jujutsu Kaisen/Season 2/bangumi.ini", "[Bangumi]\nID=369304\nOffset=-24\n");
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("Jujutsu Kaisen/Season 2/Jujutsu Kaisen (2020) - S02E03 - Hidden Inventory 3 [WEBRip-1080p][10bit][x265][AAC 2.0][JA]-LoliHouse.mkv")
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(3, episodeData.Item.IndexNumber, "should fix episode index automatically");
        Assert.AreEqual("懐玉-参-", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task CorrectIndexSupport()
    {
        FakePath.CreateFile("【推しの子】/Season 1 Part 3/bangumi.ini", "[Bangumi]\nID=517057\nOffset=-24\nCorrectIndex=on\n");
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("【推しの子】/Season 1 Part 3/Oshi no Ko S3 - 01.mkv")
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual(25, episodeData.Item.IndexNumber, "should use original episode index when CorrectIndex is on");
        Assert.AreEqual("入れ込み", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task GetEpisodeForSubjectWithSingleEpisode()
    {
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            IndexNumber = 0,
            Path = FakePath.CreateFile("やはり俺の青春ラブコメはまちがっている。完 OVA/[Nekomoe kissaten&VCB-Studio] Oregairu Kan [OVA][Ma10p_1080p][x265_flac].mp4"),
            SeriesProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "325587" } }
        },
            _token);
        Assert.IsNotNull(episodeData, "episode data should not be null");
        Assert.IsNotNull(episodeData.Item, "episode data should not be null");
        Assert.AreEqual("だから、思春期は終わらずに、青春は続いていく。", episodeData.Item.Name, "should return the right episode title");
    }

    [TestMethod]
    public async Task MultipleSeasonFolderRecognition()
    {
        _plugin.Configuration.AlwaysReplaceEpisodeNumber = true;

        var season = FakePath.CreateSeason(_libraryManager, "恶魔高校D×D/恶魔高校D×D");
        season.ProviderIds.Add(Constants.ProviderName, "15910");
        season.IndexNumber = 1;
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("恶魔高校D×D/恶魔高校D×D/1.mkv")
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(135870, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");
        Assert.AreEqual(1, episodeData.Item.ParentIndexNumber, "should return the right season number");

        season = FakePath.CreateSeason(_libraryManager, "恶魔高校D×D/恶魔高校D×D NEW");
        season.ProviderIds.Add(Constants.ProviderName, "48700");
        season.IndexNumber = 2;
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("恶魔高校D×D/恶魔高校D×D NEW/2.mkv")
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(288943, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");
        Assert.AreEqual(2, episodeData.Item.ParentIndexNumber, "should return the right season number");

        season = FakePath.CreateSeason(_libraryManager, "恶魔高校D×D/恶魔高校D×D BorN");
        season.ProviderIds.Add(Constants.ProviderName, "106212");
        season.IndexNumber = 3;
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("恶魔高校D×D/恶魔高校D×D BorN/3.mkv")
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(512723, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");
        Assert.AreEqual(3, episodeData.Item.ParentIndexNumber, "should return the right season number");

        season = FakePath.CreateSeason(_libraryManager, "恶魔高校D×D/恶魔高校D×D HERO");
        season.ProviderIds.Add(Constants.ProviderName, "195845");
        season.IndexNumber = 4;
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("恶魔高校D×D/恶魔高校D×D HERO/4.mkv")
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(786876, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");
        Assert.AreEqual(4, episodeData.Item.ParentIndexNumber, "should return the right season number");

        // 条目页面集号顺延自本篇，需要手动设置偏移
        FakePath.CreateLocalConfiguration("恶魔高校D×D/恶魔高校D×D OAD", new Model.LocalConfiguration
        {
            Offset = -12
        });
        season = FakePath.CreateSeason(_libraryManager, "恶魔高校D×D/恶魔高校D×D OAD");
        season.ProviderIds.Add(Constants.ProviderName, "46010");
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("恶魔高校D×D/恶魔高校D×D OAD/1.mkv")
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(189392, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");
        Assert.AreEqual(0, episodeData.Item.ParentIndexNumber, "should return the right season number");

        season = FakePath.CreateSeason(_libraryManager, "恶魔高校D×D/恶魔高校D×D DX OAD");
        season.ProviderIds.Add(Constants.ProviderName, "127827");
        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile("恶魔高校D×D/恶魔高校D×D DX OAD/2.mkv")
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(503689, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");
        Assert.AreEqual(0, episodeData.Item.ParentIndexNumber, "should return the right season number");
    }

    [TestMethod]
    public async Task MultipleSeasonEpisodesInSingleFolder()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Torrent;

        var basedir = "[Moozzi2] Nisekoi BD-BOX - S1 + S2 + OAD";
        FakePath.CreateSeries(_libraryManager, basedir);

        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile($"{basedir}/[Moozzi2] Nisekoi S1 - 04 (BD 1920x1080 x.264-10Bit Flac).mkv"),
            SeasonProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "74628" } }
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(1, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
        Assert.AreEqual(4, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
        Assert.AreEqual(350240, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile($"{basedir}/[Moozzi2] Nisekoi S2 - 11 (BD 1920x1080 x.264-10Bit FLACx2).mkv"),
            SeasonProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "114758" } }
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(2, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
        Assert.AreEqual(11, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
        Assert.AreEqual(512852, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");

        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
    }

    [TestMethod]
    public async Task MultipleSeasonEpisodesInSingleFolder2()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Torrent;

        var basedir = "[アニメ BD] 魔法少女リリカルなのは+A's+StrikerS+劇場版(The MOVIE 1st&2nd A's) 全54話+特典+CDx51+Scans(1920x1080 HEVC 10bit FLAC+DTS-HDMA Sub(chi+eng+jpn) chap)";
        FakePath.CreateSeries(_libraryManager, basedir);

        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile($"{basedir}/[アニメ BD] 魔法少女リリカルなのは 無印(第1期) 第04話「ライバル！？もうひとりの魔法少女なの！」(1424x1068 HEVC 10bit FLAC softSub(chs+cht+eng) chap).mkv"),
            SeasonProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "1262" } }
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(1, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
        Assert.AreEqual(4, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
        Assert.AreEqual(3687, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile($"{basedir}/[アニメ BD] 魔法少女リリカルなのはA's(第2期) 第06話「それは小さな願いなの（後編）」(1416x1068 HEVC 10bit FLAC softSub(chs+cht+eng+jpn) chap).mkv"),
            SeasonProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "1263" } }
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(2, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
        Assert.AreEqual(6, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
        Assert.AreEqual(3702, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");

        episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile($"{basedir}/[アニメ BD] 魔法少女リリカルなのはStrikerS(第3期) 第21話「決戦」(1912x1068 HEVC 10bit FLAC softSub(chs+cht+eng) chap).mkv"),
            SeasonProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "1264" } }
        },
            _token);
        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(3, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
        Assert.AreEqual(21, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
        Assert.AreEqual(3730, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");

        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
    }

    [TestMethod]
    public async Task SplitCour()
    {
        var previousParser = _plugin.Configuration.EpisodeParser;
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Torrent;
        var previousCrossSubject = _plugin.Configuration.AllowCrossSubjectEpisodeMatching;
        _plugin.Configuration.AllowCrossSubjectEpisodeMatching = true;
        try
        {
            var basedir = "[DBD-Raws][魔王学院的不适任者 第二季][01-24TV全集][1080P][BDRip][HEVC-10bit][FLAC][MKV]";
            FakePath.CreateSeries(_libraryManager, basedir);

            var episodeData = await _provider.GetMetadata(new EpisodeInfo
            {
                Path = FakePath.CreateFile($"{basedir}/[DBD-Raws][Maou Gakuin no Futekigousha S2][04][1080P][BDRip][HEVC-10bit][FLAC].mkv"),
                SeasonProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "330054" } }
            },
                _token);
            Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
            Assert.AreEqual(2, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
            Assert.AreEqual(4, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
            Assert.AreEqual(1156373, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");

            episodeData = await _provider.GetMetadata(new EpisodeInfo
            {
                Path = FakePath.CreateFile($"{basedir}/[DBD-Raws][Maou Gakuin no Futekigousha S2][21][1080P][BDRip][HEVC-10bit][FLAC].mkv"),
                SeasonProviderIds = new Dictionary<string, string> { { Constants.ProviderName, "330054" } }
            },
                _token);
            Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
            Assert.AreEqual(3, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
            Assert.AreEqual(21, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
            Assert.AreEqual(1306674, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");
        }
        finally
        {
            _plugin.Configuration.AllowCrossSubjectEpisodeMatching = previousCrossSubject;
            _plugin.Configuration.EpisodeParser = previousParser;
        }
    }

    [TestMethod]
    public async Task NonMainStoryWithContinuousEpisodeNumber()
    {
        _plugin.Configuration.EpisodeParser = EpisodeParserType.Torrent;

        const string SeriesDir = "Clannad+Clannad After Story [BD 1920x1080 HEVC-10bit AAC]";
        const string SeasonDir = "S2";
        const string EpisodeFile = "Clannad After Story 23 [BD 1920x1080 HEVC-10bit AAC ASSx2].mkv";

        FakePath.CreateSeries(_libraryManager, SeriesDir);

        var season = FakePath.CreateSeason(_libraryManager, $"{SeriesDir}/{SeasonDir}");
        season.ProviderIds.Add(Constants.ProviderName, "876");
        season.IndexNumber = 2;
        var episodeData = await _provider.GetMetadata(new EpisodeInfo
        {
            Path = FakePath.CreateFile($"{SeriesDir}/{SeasonDir}/{EpisodeFile}")
        },
            _token);

        Assert.IsTrue(episodeData.HasMetadata, "episode data should not be null");
        Assert.AreEqual(0, episodeData.Item.ParentIndexNumber.GetValueOrDefault(), "should return the right ParentIndexNumber");
        Assert.AreEqual(23, episodeData.Item.IndexNumber.GetValueOrDefault(), "should return the right IndexNumber");
        Assert.AreEqual(7542, int.Parse(episodeData.Item.ProviderIds[Constants.ProviderName]), "should return the right episode id");

        _plugin.Configuration.EpisodeParser = EpisodeParserType.Basic;
    }
}
