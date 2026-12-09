import 'material-design-icons-iconfont/dist/material-design-icons.css';
await import(new URLSearchParams(location.search).has('production') ? '../dist/bangumi.js' : '../src/main.ts');
const config = {
    BaseServerUrl: 'https://api.bgm.tv',
    BaseWebsiteUrl: 'https://bgm.tv',
    ProxyServerUrl: '',
    RequestTimeout: 5000,
    SeasonGuessMaxSearchCount: 2,
    RatingUpdateMinInterval: 14,
    TranslationPreference: 'Chinese',
    PersonTranslationPreference: 'Original',
    EpisodeParser: 'Torrent',
    AllowCrossSubjectEpisodeMatching: false,
    ImportMissingEpisodes: false,
    ImportUnairedEpisodes: false,
    EnabledMissingEpisodeLibraries: [],
    DaysBeforeUsingArchiveData: 14,
    SkipNSFWPlaybackReport: true,
    PrivateNSFWPlaybackReport: false,
    ReportPlaybackStatusToBangumi: true,
    ReportManualStatusChangeToBangumi: false,
    MiscExcludeRegexFullPath: 'Extras',
    MiscExcludeRegexFolderName: 'Extras',
    MiscExcludeRegexFileName: 'NCOP',
    SpExcludeRegexFullPath: '',
    SpExcludeRegexFolderName: 'SP',
    SpExcludeRegexFileName: 'SP',
    ExcludeWhitelistRegexFullPath: '',
    ExcludeWhitelistRegexFolderName: '',
    ExcludeWhitelistRegexFileName: '',
    FutureSetting: { preserve: true },
};
let saved,
    loads = 0;
let confirmed = false;
let oauthClientId = '';
let relationScenario = 'normal';
const toolCalls = [];
let directoryType;
let directorySections = [];
const existingSections = [
    { Selector: '*.mkv', Id: 0, Offset: 7, Report: false, Skip: false, CorrectIndex: true, Type: 'Special' },
];
const report = document.querySelector('#report');
const nativeFetch = window.fetch.bind(window);
let scanSignal;
window.fetch = async (input, options) => {
    const url = String(input);
    if (!url.includes('Tools/EpisodeSubjectMismatch/Scan?')) return nativeFetch(input, options);
    toolCalls.push({ url, type: 'GET', headers: options.headers });
    scanSignal = options.signal;
    const scenario = relationScenario;
    const encoder = new TextEncoder();
    const frame = (event, data) => encoder.encode(`event: ${event}\ndata: ${JSON.stringify(data)}\n\n`);
    const item = (index) => ({
        Id: `relation-${index}`,
        Name: index ? '无法校验的剧集' : '第十三集',
        SeriesName: '测试动画',
        SeasonName: '第一季',
        SeasonId: 'relation-season',
        Path: '/media/Show/Season 1/13.mkv',
        EpisodeBangumiId: 123,
        SeasonBangumiId: 100,
        ActualSubjectId: index ? null : 200,
        Status: index ? 'Unverified' : 'Mismatch',
        Reason: index ? '查询失败，请重试' : '归属不同',
    });
    let timer;
    const stream = new ReadableStream({
        start(controller) {
            controller.enqueue(
                frame('progress', {
                    ScannedCount: 20,
                    TotalItemCount: 40,
                    CheckedCount: 20,
                    SkippedCount: 0,
                    Items: [item(0)],
                }),
            );
            timer = setTimeout(
                () => {
                    if (scenario === 'failure') {
                        controller.enqueue(frame('error', { Message: '模拟查询失败' }));
                    } else {
                        controller.enqueue(
                            frame('progress', {
                                ScannedCount: 40,
                                TotalItemCount: 40,
                                CheckedCount: 39,
                                SkippedCount: 0,
                                Items: [item(1)],
                            }),
                        );
                        controller.enqueue(
                            frame('complete', {
                                ScannedCount: 40,
                                TotalItemCount: 40,
                                CheckedCount: 39,
                                SkippedCount: 0,
                                Items: [],
                            }),
                        );
                    }
                    controller.close();
                },
                scenario === 'slow' ? 1000 : 5,
            );
        },
        cancel() {
            clearTimeout(timer);
        },
    });
    return new Response(stream, { headers: { 'Content-Type': 'text/event-stream' } });
};
const services = {
    api: {
        getPluginConfiguration: async () => {
            loads++;
            return structuredClone(config);
        },
        updatePluginConfiguration: async (id, value) => {
            saved = value;
        },
        getUrl: (path) => path,
        serverAddress: () => location.origin + '/jellyfin',
        setRequestHeaders: (headers) => {
            headers.Authorization = 'MediaBrowser mock';
        },
        getScheduledTasks: async () => [{ Id: 'archive-task', Key: 'ArchiveDataDownloadTask', Category: 'Bangumi' }],
        getCurrentUserId: () => 'test-user',
        getCurrentUser: async () => ({ Id: 'test-user', Name: '测试用户' }),
        getUsers: async () => [
            { Id: 'test-user', Name: '测试用户' },
            { Id: 'another', Name: '其他用户' },
        ],
        getJSON: async (url) => {
            if (url.endsWith('/OAuth/Application'))
                return { clientId: oauthClientId, callbackUrl: location.origin + '/jellyfin/Plugins/Bangumi/OAuth' };
            if (url.includes('/MediaLibrary/Libraries'))
                return [{ Id: '11111111-1111-1111-1111-111111111111', Name: '动漫' }];
            const state = new URLSearchParams(location.search).get('auth');
            if (url.includes('OAuthState') && ['bound', 'expired'].includes(state))
                return {
                    nickname: '测试 Bangumi 账号',
                    effective: '2026-01-01T12:00:00',
                    expire: '2027-01-01T12:00:00',
                    autoRefresh: true,
                    expired: state === 'expired',
                };
            return url.includes('Archive')
                ? new URLSearchParams(location.search).get('archive') === 'ready'
                    ? {
                          size: 187432960,
                          path: '/var/lib/jellyfin/plugins/Bangumi/archive',
                          time: '2026-09-09T01:00:00+08:00',
                      }
                    : { size: 0 }
                : null;
        },
        fetch: async ({ url, data, type }) => {
            if (url.endsWith('/OAuth/Application') && type === 'POST') {
                const payload = JSON.parse(data);
                oauthClientId = payload.action === 'replace' ? payload.clientId : '';
                return new Response(null, { status: 204 });
            }
            if (url.includes('/MediaLibrary/Items') || url.includes('/MediaLibrary/Folders/'))
                toolCalls.push({ url, data });
            if (url.includes('/MediaLibrary/Folders/')) {
                const start = Number(new URL(url, location.href).searchParams.get('startIndex') || 0);
                return new Response(
                    JSON.stringify({
                        Items: Array.from({ length: Math.min(20, 25 - start) }, (_, index) => ({
                            Id: 'folder-' + (start + index),
                            ParentId: 'series',
                            Type: 'Folder',
                            Name: 'Part ' + (start + index),
                            Path: '/media/anime/Part ' + (start + index),
                        })),
                        TotalRecordCount: 25,
                    }),
                );
            }
            if (url.includes('/MediaLibrary/Libraries'))
                return new Response(JSON.stringify([{ Id: 'name:Anime', Name: '动漫' }]));
            if (url.includes('/MediaLibrary/Configuration/') && type === 'PUT') {
                const payload = JSON.parse(data);
                directoryType = payload.Type;
                directorySections = payload.Sections;
            }
            if (url.includes('/MediaLibrary/Preview/')) {
                toolCalls.push({ url, data });
                const query = new URL(url, location.origin).searchParams;
                const offset = Number(query.get('offset') || 0);
                return new Response(
                    JSON.stringify({
                        EpisodeId: query.get('episodeId') || 'sample-1',
                        FileName: 'Example - 27.mkv',
                        Parser: 'Torrent',
                        DetectedIndex: 27,
                        BangumiIndex: 27 - offset,
                        JellyfinIndex: query.get('correctIndex') === 'true' ? 27 - offset : 27,
                        Message: '模拟预览，不写入配置或元数据。',
                    }),
                );
            }
            if (url.includes('Tools/EpisodeSubjectMismatch/')) {
                toolCalls.push({ url, data, type });
                if (url.endsWith('/Libraries')) return new Response(JSON.stringify([{ Id: 'anime', Name: '动漫' }]));
            }
            if (url.includes('Tools/MissingTitle/')) {
                toolCalls.push({ url, data });
                const items = [
                    {
                        Id: 'title-1',
                        SeriesId: 'series-1',
                        SeriesName: '总之就是非常可爱',
                        Name: '[Airota&LoliHouse] Tonikaku Kawaii：Seifuku [WebRip 1080p HEVC-10bit AAC ASSx2]',
                        Path: '/bangumi/トニカクカワイイ/OVA/[Airota&LoliHouse] Tonikaku Kawaii：Seifuku [WebRip 1080p HEVC-10bit AAC ASSx2].mkv',
                        BangumiId: '1143188',
                        Reason: '标题与文件名一致',
                    },
                    {
                        Id: 'title-2',
                        SeriesId: 'series-1',
                        SeriesName: '总之就是非常可爱',
                        Name: 'Tonikaku Kawaii S02E01',
                        Path: '/bangumi/トニカクカワイイ/S2/Tonikaku Kawaii S02E01.mkv',
                        BangumiId: '1234567',
                        Reason: '标题与文件名一致',
                    },
                    {
                        Id: 'title-3',
                        SeriesId: 'series-2',
                        SeriesName: '半泽直树',
                        Name: 'Hanzawa.Naoki.S02E03.2020.Friday.WEB-DL.1080p.H264.AAC-AREY',
                        Path: '/bangumi/半泽直树/S2/Hanzawa.Naoki.S02E03.2020.Friday.WEB-DL.1080p.H264.AAC-AREY.mkv',
                        BangumiId: '2345678',
                        Reason: '标题与文件名一致',
                    },
                ];
                return new Response(
                    JSON.stringify(
                        url.endsWith('/Libraries')
                            ? [{ Id: 'anime', Name: '动漫' }]
                            : url.endsWith('/Refresh')
                              ? {
                                    QueuedCount: data.items.split(',').length,
                                    QueuedItemIds: data.items.split(','),
                                    SkippedCount: 0,
                                    FailedCount: 0,
                                }
                              : items,
                    ),
                );
            }
            if (/Tools\/(DuplicatedEpisodesDetector|FixEpisodeMetadata|MissingBangumiId)\//.test(url)) {
                toolCalls.push({ url, data });
                const result = url.endsWith('/Libraries')
                    ? [{ Id: 'name:Anime', Name: '动漫' }]
                    : url.endsWith('/Scan')
                      ? [
                            {
                                BangumiId: 1,
                                Title: '重复剧集',
                                Items: [
                                    {
                                        Id: 'file-1',
                                        Path: '/media/duplicate.mkv',
                                        LastModified: '2026-01-01',
                                        Ticks: 600000000,
                                    },
                                    {
                                        Id: 'file-2',
                                        Path: '/media/new.mkv',
                                        LastModified: '2026-02-01',
                                        Ticks: 600000000,
                                    },
                                    {
                                        Id: 'file-3',
                                        Path: '/media/tied.mkv',
                                        LastModified: '2026-02-01',
                                        Ticks: 600000000,
                                    },
                                ],
                            },
                        ]
                      : url.split('?')[0].endsWith('/Items')
                        ? [
                              {
                                  Id: 'missing-1',
                                  SeriesId: 'series-1',
                                  SeriesName: '测试系列',
                                  SeasonId: 'season-1',
                                  SeasonName: '第一季',
                                  Name: '缺失 ID 的剧集',
                                  Path: '/media/missing.mkv',
                                  BangumiProviderEnabled: true,
                              },
                              {
                                  Id: 'disabled-1',
                                  SeriesId: 'series-1',
                                  SeriesName: '测试系列',
                                  SeasonId: 'season-1',
                                  SeasonName: '第一季',
                                  Name: '未启用提供程序',
                                  BangumiProviderEnabled: false,
                              },
                          ]
                        : url.endsWith('/Refresh')
                          ? {
                                QueuedCount: 1,
                                QueuedItemIds: ['missing-1'],
                                FailedCount: 0,
                                SkippedCount: 0,
                                ProviderDisabledCount: 0,
                            }
                          : url.endsWith('/Run')
                            ? { TotalCount: 10, RemovedCount: 2, ValidCount: 7, NoIdCount: 1 }
                            : null;
                return new Response(JSON.stringify(result));
            }
            return new Response(
                JSON.stringify(
                    url.includes('/Configuration/')
                        ? {
                              ItemId: 'series',
                              ItemName: '测试番剧',
                              Exists: true,
                              DirectoryPath: '/media/anime',
                              Id: 1,
                              Type: directoryType,
                              Sections: directorySections,
                          }
                        : {
                              Items: [
                                  {
                                      Id: 'series',
                                      Type: 'Series',
                                      Name: '测试番剧',
                                      Path: '/media/anime',
                                      Children: [],
                                  },
                              ],
                              Libraries: [],
                              TotalRecordCount: 1,
                              TotalItemCount: 1,
                          },
                ),
            );
        },
    },
    dashboard: {
        showLoadingMsg() {},
        hideLoadingMsg() {},
        processPluginConfigurationUpdateResult() {
            report.textContent = '模拟保存成功';
        },
        alert(message) {
            report.textContent = typeof message === 'string' ? message : message.message;
        },
        confirm(message, title, cb) {
            cb(confirmed);
        },
        navigate() {},
    },
};
const previewTheme = new URLSearchParams(location.search).get('theme');
if (['light', 'purple'].includes(previewTheme)) document.body.classList.add(previewTheme);
const app = document.createElement('jellyfin-plugin-bangumi');
app.services = services;
document.querySelector('#page').append(app);
document.querySelector('#theme').onclick = () => document.body.classList.toggle('light');
document.querySelector('#remount').onclick = () => {
    app.remove();
    document.querySelector('#page').append(app);
};
const tick = () => new Promise((resolve) => setTimeout(resolve, 50));
const assert = (value, message) => {
    if (!value) throw new Error(message);
};
document.querySelector('#run').onclick = async () => {
    try {
        const root = app.shadowRoot;
        const entryUrl = new URL(location.href);
        entryUrl.hash = '';
        history.replaceState(history.state, '', entryUrl);
        root.querySelector('[data-target=network]').click();
        await new Promise((resolve) => {
            window.addEventListener('popstate', resolve, { once: true });
            history.back();
        });
        assert(
            root.querySelector('.bangumi-settings-panel.active').dataset.section === 'account',
            '后退到默认入口恢复账号页',
        );
        await new Promise((resolve) => {
            window.addEventListener('popstate', resolve, { once: true });
            history.forward();
        });
        assert(root.querySelector('.bangumi-settings-panel.active').dataset.section === 'network', '前进恢复网络页');
        const saveBar = root.querySelector('.submit-button-container');
        assert(saveBar.hidden, '初始无修改隐藏保存栏');
        const dirtyField = root.querySelector('#ReportPlaybackStatusToBangumi');
        dirtyField.click();
        assert(!saveBar.hidden, '修改后显示保存栏');
        dirtyField.click();
        assert(saveBar.hidden, '还原原值隐藏保存栏');
        root.querySelector('[data-target=archive]').click();
        assert(!root.querySelector('#config-archive-update-task').disabled, '有无数据库都能进入计划任务');
        assert(
            root.querySelector('#RefreshRatingWhenArchiveUpdate').closest('bangumi-checkbox-group'),
            '离线更新选项分组',
        );
        root.querySelector('[data-target=account]').click();
        const checkbox = root.querySelector('#ReportPlaybackStatusToBangumi');
        const checkboxLabel = root.querySelector('label[for=ReportPlaybackStatusToBangumi]');
        assert(checkbox.closest('bangumi-checkbox')?.shadowRoot, 'Checkbox 独立组件');
        const checked = checkbox.checked;
        checkboxLabel.click();
        assert(checkbox.checked !== checked, '点击整行标签切换');
        checkbox.disabled = true;
        checkboxLabel.click();
        assert(checkbox.checked !== checked, '禁用组件不切换');
        checkbox.disabled = false;
        checkboxLabel.click();
        assert(checkbox.checked === checked, '恢复勾选状态');
        const skipReport = root.querySelector('#SkipNSFWPlaybackReport');
        const privateReport = root.querySelector('#PrivateNSFWPlaybackReport');
        assert(privateReport.closest('bangumi-checkbox-group'), 'NSFW 选项分组');
        assert(privateReport.disabled && privateReport.getClientRects().length, '禁用上报时私密选项可见但禁用');
        skipReport.click();
        assert(!privateReport.disabled, '允许上报后私密选项可用');
        privateReport.checked = true;
        skipReport.click();
        root.querySelector('label[for=PrivateNSFWPlaybackReport]').click();
        assert(privateReport.disabled && privateReport.checked, '禁用保留原有私密设置且不可切换');
        privateReport.checked = config.PrivateNSFWPlaybackReport;
        root.querySelector('[data-target=network]').click();
        assert(root.querySelector('bangumi-navigation')?.shadowRoot, '独立导航组件');
        assert(root.querySelector('[data-target=network]').getAttribute('aria-current') === 'page', '导航选中状态');
        assert(root.querySelectorAll('bangumi-navigation [aria-current=page]').length === 1, '仅一个当前页面');
        assert(root.querySelector('.bangumi-settings-panel.active').dataset.section === 'network', '导航与面板同步');
        assert(getComputedStyle(root.querySelector('#BaseServerUrl')).borderRadius === '10px', 'Shadow DOM 样式隔离');
        const customSelect = root.querySelector('#RequestTimeout').closest('bangumi-select');
        const trigger = customSelect.shadowRoot.querySelector('button');
        trigger.click();
        assert(trigger.getAttribute('aria-expanded') === 'true', '自定义下拉展开');
        trigger.click();
        assert(trigger.getAttribute('aria-expanded') === 'false', '再次点击收起');
        trigger.click();
        assert(trigger.getAttribute('aria-expanded') === 'true', '收起后可立即重新展开');
        customSelect.shadowRoot.querySelector('[data-index="1"]').click();
        assert(
            root.querySelector('#RequestTimeout').value === '10000' && trigger.textContent === '10 秒',
            '自定义选项同步原生值',
        );
        trigger.click();
        trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true }));
        trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
        assert(root.querySelector('#RequestTimeout').value === '60000', '键盘选择');
        trigger.click();
        trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
        assert(trigger.getAttribute('aria-expanded') === 'false', 'Escape 关闭');
        root.querySelector('#RequestTimeout').value = '10000';
        customSelect.refresh();
        root.querySelector('#bangumiConfigurationForm').requestSubmit();
        await tick();
        assert(
            root.querySelector('[type=submit]').closest('bangumi-button')?.getAttribute('variant') === 'primary',
            '保存使用主要按钮组件',
        );
        assert(
            !root.querySelector('[type=submit]').disabled &&
                !root.querySelector('[type=submit]').hasAttribute('aria-busy'),
            '保存后按钮恢复',
        );
        assert(saveBar.hidden, '保存成功隐藏保存栏');
        assert(saved.RequestTimeout === 10000 && saved.FutureSetting.preserve, '保存类型与未知字段保留');
        saved = null;
        root.querySelector('#BaseServerUrl').value = 'invalid url';
        root.querySelector('#bangumiConfigurationForm').requestSubmit();
        await tick();
        assert(!saved, '无效地址禁止保存');
        root.querySelector('#BaseServerUrl').value = config.BaseServerUrl;
        root.querySelector('[data-target=account]').click();
        const accountRoot = root.querySelector('bangumi-oauth-container').shadowRoot;
        assert(accountRoot && !root.querySelector('#bangumi-oauth-btn'), '授权区独立 Shadow DOM');
        root.querySelector('bangumi-oauth-container').shadowRoot.querySelector('#bangumi-jellyfin-user-switch').click();
        assert(
            !root.querySelector('bangumi-oauth-container').shadowRoot.querySelector('#bangumi-jellyfin-user-menu')
                .hidden,
            '用户菜单在 Shadow DOM 内保持打开',
        );
        root.querySelector('[data-target=metadata]').click();
        const missingLibraries = root.querySelector('#EnabledMissingEpisodeLibraries');
        assert(
            !root.querySelector('#ImportMissingEpisodes').checked &&
                missingLibraries.querySelectorAll('input:checked').length === 0,
            '缺集默认关闭',
        );
        root.querySelector('#ImportMissingEpisodes').click();
        missingLibraries.querySelector('label').click();
        root.querySelector('#bangumiConfigurationForm').requestSubmit();
        await tick();
        assert(
            saved.ImportMissingEpisodes &&
                saved.EnabledMissingEpisodeLibraries[0] === missingLibraries.querySelector('input').value,
            '缺集开关和媒体库数组保存',
        );
        missingLibraries.querySelector('label').click();
        root.querySelector('#bangumiConfigurationForm').requestSubmit();
        await tick();
        assert(saved.EnabledMissingEpisodeLibraries.length === 0, '取消全部媒体库选中');

        root.querySelector('[data-target=episode-parser]').click();
        const parser = root.querySelector('#EpisodeParser');
        const parserSelect = parser.closest('bangumi-select').shadowRoot;
        assert(parser.value === config.EpisodeParser, '解析器下拉选择回填');
        parserSelect.querySelector('button').click();
        parserSelect.querySelector('[data-index="0"]').click();
        assert(
            parser.value === 'Basic' && root.querySelector('[episode-parser=Basic]').style.display !== 'none',
            '下拉选择与解析器设置分组联动',
        );
        parserSelect.querySelector('button').click();
        parserSelect.querySelector('[data-index="2"]').click();
        assert(parser.value === 'Torrent', '恢复混合解析器');

        const firstTab = root.querySelector('[role=tab]');
        firstTab.click();
        firstTab.dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true }));
        assert(
            root.querySelector('[data-tab=tabRegexTools]').getAttribute('aria-selected') === 'true',
            '正则标签页键盘切换',
        );

        root.querySelector('#RegexToolGenerateBtn').click();
        assert(root.querySelector('#RegexToolPatternOutput').value.includes('\\('), '正则生成');
        root.querySelector('[data-target=media-library]').click();
        await tick();
        assert(
            root
                .querySelector('#bangumi-media-library-select')
                .closest('bangumi-select')
                .shadowRoot.querySelector('button').textContent === '全部媒体库',
            '动态下拉选项刷新',
        );
        assert(!toolCalls.some((call) => call.url.includes('/MediaLibrary/Items')), '打开页面不加载媒体目录');
        const librarySelect = root.querySelector('#bangumi-media-library-select');
        assert(
            librarySelect.value === '*' && !librarySelect.querySelector('option[value=""]'),
            '默认全部媒体库且无占位选项',
        );
        assert(!root.querySelector('#bangumi-media-library-submit').disabled, '默认允许搜索全部媒体库');
        root.querySelector('#bangumi-media-library-submit').click();
        await tick();
        const allLibrariesCalls = toolCalls.filter((call) => call.url.includes('/MediaLibrary/Items'));
        assert(
            allLibrariesCalls.length === 1 &&
                new URL(allLibrariesCalls[0].url, location.href).searchParams.get('libraryId') === '',
            '点击搜索后查询全部媒体库',
        );
        assert(
            new URL(allLibrariesCalls[0].url, location.href).searchParams.get('limit') === '20',
            '系列列表每页 20 条',
        );
        assert(!toolCalls.some((call) => call.url.includes('/MediaLibrary/Folders/')), '系列列表不提前加载子目录');
        root.querySelector('.bangumi-media-list-enter').click();
        await tick();
        assert(root.querySelectorAll('.bangumi-media-list-item').length === 20, '进入系列才加载第一页子目录');
        root.querySelector('#bangumi-media-library-next').click();
        await tick();
        assert(root.querySelectorAll('.bangumi-media-list-item').length === 5, '子目录第二页加载剩余条目');
        const folderCalls = toolCalls.filter((call) => call.url.includes('/MediaLibrary/Folders/'));
        assert(
            new URL(folderCalls.at(-1).url, location.href).searchParams.get('startIndex') === '20',
            '子目录分页发送偏移量',
        );
        root.querySelector('#bangumi-media-library-back').click();
        await tick();
        assert(
            toolCalls.filter((call) => call.url.includes('/MediaLibrary/Items')).length === 1,
            '返回系列列表复用当前页',
        );
        librarySelect.value = 'name:Anime';
        librarySelect.dispatchEvent(new Event('change'));
        await tick();
        assert(
            toolCalls.filter((call) => call.url.includes('/MediaLibrary/Items')).length === allLibrariesCalls.length,
            '选择媒体库不自动搜索',
        );
        root.querySelector('#bangumi-media-library-submit').click();
        await tick();
        assert(
            root.querySelector('.bangumi-media-list-edit').closest('bangumi-button')?.hasAttribute('icon'),
            '媒体库配置操作使用图标按钮',
        );
        root.querySelector('.bangumi-media-list-edit').click();
        await tick();
        let dialog = root.querySelector('#bangumi-media-library-dialog');
        assert(dialog?.open && dialog.querySelector('#bangumi-media-config-id').value === '1', '媒体库弹窗读取');
        const getDialogFrame = (element) =>
            [element.querySelector('.formDialogHeader'), element.querySelector('.formDialogFooter')].map((part) => {
                const style = getComputedStyle(part);
                return [style.position, style.padding, style.borderBlockStartWidth, style.borderBlockEndWidth].join();
            });
        const mediaDialogFrame = getDialogFrame(dialog);
        assert(!dialog.querySelector('#bangumi-media-config-sections'), '不提供按文件名覆盖配置编辑入口');
        const typeSelect = dialog.querySelector('#bangumi-media-config-directory-type');
        const typeSegments = typeSelect.closest('bangumi-segmented-select').shadowRoot;
        assert(
            typeSelect.value === 'Auto' && typeSegments.querySelector('input:checked').value === 'Auto',
            '旧配置默认 Auto',
        );
        typeSegments.querySelector('input[value=Normal]').click();
        assert(typeSelect.value === 'Normal', '目录类型分段选择同步');
        const preview = dialog.querySelector('bangumi-episode-preview').shadowRoot;
        assert(dialog.querySelector('#bangumi-media-offset-options').hidden, '无偏移隐藏映射选项');
        assert(preview.querySelector('#detected').textContent === '27', '随机剧集预览');
        const sampleRequests = toolCalls.filter((call) => call.url.includes('/MediaLibrary/Preview/')).length;
        dialog.querySelector('#bangumi-media-config-offset').value = '26';
        dialog.querySelector('#bangumi-media-config-offset').dispatchEvent(new Event('input', { bubbles: true }));
        assert(!dialog.querySelector('#bangumi-media-offset-options').hidden, '非零偏移显示映射选项');
        assert(
            preview.querySelector('#bangumi').textContent === '1' &&
                preview.querySelector('#jellyfin').textContent === '27',
            '偏移预览',
        );
        dialog.querySelector('#bangumi-media-config-correct-index').click();
        assert(preview.querySelector('#jellyfin').textContent === '1', '修正集数预览');
        assert(
            toolCalls.filter((call) => call.url.includes('/MediaLibrary/Preview/')).length === sampleRequests,
            '偏移和修正仅本地计算',
        );

        dialog.querySelector('form').requestSubmit();
        await tick();
        assert(directoryType === 'Normal', '目录类型随配置保存');
        assert(!root.querySelector('#bangumi-media-library-dialog'), '媒体库弹窗保存关闭清理');
        directorySections = structuredClone(existingSections);
        root.querySelector('.bangumi-media-list-edit').click();
        await tick();
        assert(root.querySelector('#bangumi-media-library-dialog')?.open, '媒体库弹窗可以重新打开');
        dialog = root.querySelector('#bangumi-media-library-dialog');
        assert(dialog.querySelector('#bangumi-media-config-directory-type').value === 'Normal', '已保存类型重新回填');
        const rulePreview = dialog.querySelector('bangumi-episode-preview').shadowRoot;
        assert(
            !dialog.querySelector('#bangumi-media-offset-options').hidden &&
                rulePreview.querySelector('#bangumi').textContent === '20' &&
                rulePreview.querySelector('#jellyfin').textContent === '20',
            '预览继续应用已有文件名规则',
        );
        dialog
            .querySelector('#bangumi-media-config-directory-type')
            .closest('bangumi-segmented-select')
            .shadowRoot.querySelector('input[value=Special]')
            .click();
        dialog.querySelector('form').requestSubmit();
        await tick();
        assert(directoryType === 'Special', '特典类型保存');
        assert(
            JSON.stringify(directorySections) === JSON.stringify(existingSections),
            '保存目录配置保留已有文件名规则',
        );
        root.querySelector('.bangumi-media-list-edit').click();
        await tick();
        assert(
            root.querySelector('#bangumi-media-library-dialog').querySelector('#bangumi-media-config-directory-type')
                .value === 'Special',
            '特典类型重新回填',
        );
        root.querySelector('#bangumi-media-library-dialog').close();
        await tick();
        assert(!root.querySelector('#bangumi-media-library-dialog'), '原生关闭弹窗清理');
        root.querySelector('[data-target=tools]').click();
        assert(root.querySelector('.submit-button-container').hidden, '工具页不显示保存');
        const toolsRoot = root.querySelector('bangumi-tools').shadowRoot;
        const cards = toolsRoot.querySelectorAll('.card');
        cards[0].click();
        let tool = toolsRoot.querySelector('bangumi-tool-duplicates').shadowRoot;
        tool.querySelector('#scan').click();
        await tick();
        assert(tool.querySelector('#results input'), '重复剧集扫描');
        assert(
            tool.querySelectorAll('#results input:checked').length === 2 &&
                Array.from(tool.querySelectorAll('#results input')).find((input) => input.value === 'file-2')
                    ?.checked === false,
            '默认只保留首个最新文件',
        );
        assert(
            tool.querySelector('.episode-details-link').target === '_blank' &&
                tool.querySelector('.episode-details-link').hash === '#/details?id=file-1',
            '视频详情新窗口链接',
        );
        tool.querySelector('#results input').checked = true;
        tool.querySelector('#delete').click();
        await tick();
        assert(!toolCalls.some((call) => call.url.endsWith('/Delete')), '取消删除不发送请求');
        confirmed = true;
        tool.querySelector('#delete').click();
        await tick();
        assert(
            toolCalls.some((call) => call.url.endsWith('/Delete') && call.data.items === 'file-1,file-3'),
            '删除仅提交勾选 ID',
        );
        toolsRoot.querySelector('#back').click();
        await tick();
        cards[1].click();
        tool = toolsRoot.querySelector('bangumi-tool-fix-metadata').shadowRoot;
        tool.querySelector('#run').click();
        await tick();
        assert(tool.querySelector('[role=status]').textContent.includes('移除 2'), '元数据修正结果');
        toolsRoot.querySelector('#back').click();
        await tick();
        cards[2].click();
        tool = toolsRoot.querySelector('bangumi-tool-missing-id').shadowRoot;
        await tick();
        assert(tool.querySelector('#library').options.length === 2, '缺失 ID 工具加载媒体库');
        assert(tool.querySelector('#recent-only').checked, '缺失 ID 默认只搜索近一个月更新的视频');
        assert(getComputedStyle(tool.querySelector('#library')).opacity === '0', '工具内部原生下拉由组件隐藏');
        tool.querySelector('#library').value = 'name:Anime';
        tool.querySelector('#library').dispatchEvent(new Event('change'));
        tool.querySelector('#scan').click();
        await tick();
        assert(
            toolCalls.some((call) =>
                call.url.includes('MissingBangumiId/Items?recentOnly=true&libraryId=name%3AAnime'),
            ),
            '缺失 ID 扫描传递最近更新筛选和所选媒体库',
        );
        assert(
            tool.querySelectorAll('.missing-series').length === 1 &&
                tool.querySelectorAll('.missing-season').length === 1,
            '相同系列季度合并分组',
        );
        assert(tool.querySelector('bangumi-checkbox-group').children.length === 2, '同季视频组成 Checkbox Group');
        assert(tool.querySelector('.result-group-header a').hash === '#/details?id=season-1', '单季详情链接');
        assert(
            tool.querySelector('.result-group-header h3').textContent === '第一季' &&
                !tool.querySelector('.missing-season h4'),
            '单季只展示季度标题',
        );
        assert(
            tool.querySelector('#results bangumi-checkbox a[slot=actions]').target === '_blank',
            '视频详情位于行内并新窗口打开',
        );
        assert(tool.querySelector('input[data-unavailable]').disabled, '未启用提供程序不可刷新');
        tool.querySelector('#results input:not([data-unavailable])').checked = true;
        tool.querySelector('#refresh').click();
        await tick();
        assert(
            toolCalls.some((call) => call.url.includes('MissingBangumiId/Refresh') && call.data.items === 'missing-1'),
            '缺失 ID 刷新仅提交视频 ID，不包含筛选复选框',
        );
        assert(tool.querySelectorAll('input[data-unavailable]:disabled').length === 2, '刷新排队后不可重复选择');
        tool.querySelector('#recent-only').checked = false;
        tool.querySelector('#recent-only').dispatchEvent(new Event('change'));
        assert(!tool.querySelector('#results').children.length, '更改缺失 ID 时间筛选清空旧结果');
        tool.querySelector('#scan').click();
        await tick();
        assert(
            toolCalls.some((call) =>
                call.url.includes('MissingBangumiId/Items?recentOnly=false&libraryId=name%3AAnime'),
            ),
            '缺失 ID 可取消时间筛选扫描全部视频',
        );
        confirmed = false;
        toolsRoot.querySelector('#back').click();
        await tick();
        cards[3].click();
        tool = toolsRoot.querySelector('bangumi-tool-missing-title').shadowRoot;
        await tick();
        assert(tool.querySelector('#refresh').disabled, '补全标题先扫描再刷新');
        assert(tool.querySelector('#recent-only').checked, '默认只搜索近一个月更新的视频');
        tool.querySelector('#scan').click();
        await tick();
        assert(tool.querySelectorAll('input[data-item]:checked').length === 3, '缺失标题扫描默认全选');
        assert(
            toolCalls.some((call) => call.url.includes('MissingTitle/Items?recentOnly=true')),
            '扫描传递最近更新筛选',
        );
        tool.querySelector('#recent-only').click();
        assert(
            !tool.querySelector('input[data-item]') && tool.querySelector('#refresh').disabled,
            '修改日期筛选清空旧结果',
        );
        tool.querySelector('#scan').click();
        await tick();
        assert(
            toolCalls.some((call) => call.url.includes('MissingTitle/Items?recentOnly=false')),
            '可以关闭最近更新筛选',
        );
        assert(
            tool.querySelectorAll('.missing-series').length === 2 && !tool.querySelector('.missing-season'),
            '缺失标题仅按系列分组',
        );
        tool.querySelector('input[value="title-2"]').click();
        assert(tool.querySelector('#select-all').indeterminate, '部分勾选显示半选状态');
        tool.querySelector('#refresh').click();
        await tick();
        assert(
            toolCalls.some(
                (call) => call.url.includes('MissingTitle/Refresh') && call.data.items === 'title-1,title-3',
            ),
            '补全标题仅提交选中项到刷新队列',
        );
        assert(tool.querySelectorAll('input[data-queued]:disabled').length === 2, '已排队视频禁止重复提交');
        tool.querySelector('#library').dispatchEvent(new Event('change'));
        assert(
            !tool.querySelector('input[data-item]') && tool.querySelector('#refresh').disabled,
            '切换媒体库清空旧选择',
        );
        toolsRoot.querySelector('#back').click();
        await tick();
        cards[4].click();
        tool = toolsRoot.querySelector('bangumi-tool-episode-subject-mismatch').shadowRoot;
        await tick();
        assert(tool.querySelector('#library').options.length === 2, '关系扫描加载媒体库但不自动扫描');
        assert(
            tool.querySelector('#recent-only').checked && tool.querySelector('#skip-specials').checked,
            '关系扫描两个选项默认勾选',
        );
        assert(
            tool.querySelectorAll('.relation-filters bangumi-checkbox').length === 2 &&
                tool.querySelector('#recent-only').closest('bangumi-checkbox').shadowRoot,
            '关系扫描复用自有 Checkbox 组件',
        );
        tool.querySelector('#library').value = 'anime';
        tool.querySelector('#scan').click();
        await tick();
        assert(tool.querySelectorAll('.relation-row').length === 2, '关系扫描跨批次保留异常和未能校验项');
        assert(tool.querySelectorAll('.relation-group').length === 1, '关系扫描按季度跨批次合并');
        assert(
            tool.querySelector('#mismatch-count').textContent === '1' &&
                tool.querySelector('#unverified-count').textContent === '1',
            '关系扫描区分异常和查询失败',
        );
        const relationRow = tool.querySelector('.relation-row');
        assert(
            !relationRow.open && !relationRow.querySelector('.relation-detail').getClientRects().length,
            '默认折叠路径和说明',
        );
        relationRow.querySelector('summary').click();
        assert(
            relationRow.open && relationRow.querySelector('.relation-detail').getClientRects().length,
            '展开后显示文件与核对链接',
        );
        relationRow.querySelector('summary').click();
        assert(!relationRow.open, '核对后可以收起详情');
        assert(
            tool.querySelector('a[href="https://bgm.tv/subject/200"]').target === '_blank',
            '实际所属条目可打开核对',
        );
        assert(
            tool.querySelector('.result-group-header a').hash === '#/details?id=relation-season',
            '可以打开季度详情核对',
        );
        assert(
            toolCalls.some((call) =>
                call.url.includes('EpisodeSubjectMismatch/Scan?recentOnly=true&skipSpecials=true&libraryId=anime'),
            ),
            '关系扫描使用 SSE 并保留媒体库筛选',
        );
        assert(
            toolCalls
                .filter((call) => call.url.includes('EpisodeSubjectMismatch/'))
                .every((call) => call.type === 'GET'),
            '关系扫描仅发起只读请求',
        );
        tool.querySelector('#recent-only').click();
        assert(
            !tool.querySelector('#results').children.length && tool.querySelector('#overview').hidden,
            '改变日期筛选清除旧结果',
        );
        tool.querySelector('#skip-specials').click();
        tool.querySelector('#scan').click();
        await tick();
        assert(
            toolCalls.some((call) =>
                call.url.includes('EpisodeSubjectMismatch/Scan?recentOnly=false&skipSpecials=false&libraryId=anime'),
            ),
            '取消两个筛选后传递扫描选项',
        );
        tool.querySelector('#skip-specials').click();
        assert(!tool.querySelector('#results').children.length, '改变特别篇筛选清除旧结果');
        relationScenario = 'failure';
        tool.querySelector('#scan').click();
        await tick();
        assert(
            tool.querySelectorAll('.relation-row').length === 1 &&
                tool.querySelector('[role=status]').textContent.includes('扫描未完成'),
            '关系扫描部分失败保留结果并提示未完成',
        );
        relationScenario = 'slow';
        tool.querySelector('#scan').click();
        await tick();
        assert(tool.querySelectorAll('.relation-row').length === 1, '扫描结束前即时展示异常结果');
        tool.querySelector('#stop').click();
        await tick();
        assert(
            tool.querySelector('[role=status]').textContent.includes('扫描已停止') &&
                scanSignal.aborted &&
                tool.querySelectorAll('.relation-row').length === 1,
            '关系扫描立即取消事件流并保留结果',
        );
        tool.querySelector('#library').dispatchEvent(new Event('change'));
        assert(!tool.querySelector('#results').children.length, '切换媒体库清除旧扫描结果');
        tool.querySelector('#scan').click();
        await tick();
        const hiddenSignal = scanSignal;
        document.querySelector('#page').dispatchEvent(new Event('viewhide'));
        await tick();
        assert(hiddenSignal.aborted, '宿主缓存页面隐藏时取消事件流');
        document.querySelector('#page').dispatchEvent(new Event('viewshow'));
        await tick();
        tool.querySelector('#scan').click();
        await tick();
        const leavingSignal = scanSignal;
        toolsRoot.querySelector('#back').click();
        await tick();
        assert(leavingSignal.aborted, '离开工具页面取消事件流');
        relationScenario = 'normal';
        root.querySelector('[data-target=network]').click();
        assert(root.querySelector('.submit-button-container').hidden, '返回未修改设置不显示保存');
        dirtyField.click();
        root.querySelector('[data-target=metadata]').click();
        assert(!saveBar.hidden, '跨设置页保留未保存状态');
        dirtyField.click();
        assert(saveBar.hidden, '跨页还原后隐藏保存');
        const before = loads;
        document.querySelector('#page').dispatchEvent(new Event('viewshow'));
        document.querySelector('#page').dispatchEvent(new Event('pageshow'));
        await tick();
        assert(loads === before, '重复显示事件不重复加载');
        app.remove();
        document.querySelector('#page').append(app);
        await tick();
        assert(loads === before + 1, '重新挂载加载一次');
        document.querySelector('#page').dispatchEvent(new Event('viewhide'));
        document.querySelector('#page').dispatchEvent(new Event('viewshow'));
        await tick();
        assert(loads === before + 2, '缓存页面重进可恢复');
        root.querySelector('[data-target=account]').click();
        const appId = root.querySelector('#oauth-app-id');
        const secret = root.querySelector('#oauth-app-secret');
        const replace = root.querySelector('#oauth-app-replace');
        const applicationDialog = root.querySelector('#oauth-app-dialog');
        const openApplication = root.querySelector('#oauth-app-open');
        assert(!applicationDialog.open, 'OAuth 配置默认关闭');
        openApplication.click();
        assert(applicationDialog.matches(':modal'), '齿轮打开 OAuth 配置弹窗');
        assert(getDialogFrame(applicationDialog).join() === mediaDialogFrame.join(), 'OAuth 和文件夹配置共用弹窗框架');
        const copyCallback = root.querySelector('#oauth-copy');
        const callback = root.querySelector('#oauth-callback');
        const clearApplication = root.querySelector('#oauth-app-clear');
        const copyBounds = copyCallback.getBoundingClientRect();
        const callbackBounds = callback.getBoundingClientRect();
        assert(
            copyBounds.left >= callbackBounds.right &&
                Math.abs(copyBounds.top + copyBounds.height / 2 - callbackBounds.top - callbackBounds.height / 2) < 1,
            '复制按钮位于回调输入框右侧且垂直居中',
        );
        assert(
            [copyCallback, replace, clearApplication].every((button) => button.closest('bangumi-button')?.shadowRoot),
            'OAuth 操作使用设置页按钮组件',
        );
        assert(replace.form === appId.form && secret.form === appId.form, 'OAuth 提交按钮和凭据属于同一个表单');
        assert(callback.value.endsWith('/jellyfin/Plugins/Bangumi/OAuth'), '回调包含实例路径');
        const copyToast = root.querySelector('#oauth-copy-toast');
        const clipboardProperty = Object.getOwnPropertyDescriptor(navigator, 'clipboard');
        let copiedCallback = '';
        try {
            Object.defineProperty(navigator, 'clipboard', {
                configurable: true,
                value: {
                    writeText: async (value) => {
                        copiedCallback = value;
                    },
                },
            });
            copyCallback.click();
            await tick();
            assert(copiedCallback === callback.value, '复制完整回调地址');
            assert(
                copyToast.matches(':popover-open') && copyToast.textContent === '已复制回调地址',
                '复制成功显示弹窗 Toast',
            );
        } finally {
            if (clipboardProperty) Object.defineProperty(navigator, 'clipboard', clipboardProperty);
            else delete navigator.clipboard;
        }
        appId.value = 'preview';
        replace.click();
        await tick();
        assert(!oauthClientId, '缺少 Secret 时保留设置');
        secret.value = crypto.randomUUID();
        root.querySelector('#bangumiConfigurationForm').requestSubmit();
        await tick();
        assert(!JSON.stringify(saved).includes(secret.value), '通用配置不会提交 Secret');
        replace.click();
        await tick();
        assert(oauthClientId === 'preview' && !secret.value, '替换成功后清空输入框');
        const clearDialog = root.querySelector('#oauth-app-clear-dialog');
        clearApplication.click();
        assert(clearDialog.matches(':modal'), '清除应用需要确认');
        root.querySelector('#oauth-app-clear-cancel').click();
        assert(!clearDialog.open && oauthClientId === 'preview', '取消清除会保留设置');
        clearApplication.click();
        root.querySelector('#oauth-app-clear-confirm').click();
        await tick();
        assert(!oauthClientId && clearApplication.disabled, '明确清除后恢复默认');
        secret.value = crypto.randomUUID();
        root.querySelector('#oauth-app-cancel').click();
        await tick();
        assert(
            !applicationDialog.open &&
                !copyToast.matches(':popover-open') &&
                !secret.value &&
                root.activeElement === openApplication,
            '关闭后清空 Secret、关闭 Toast 并返回齿轮',
        );
        report.textContent =
            'PASS：工具扫描/确认/修正/刷新、自定义下拉/键盘/动态选项、Checkbox 标签/禁用/状态、样式隔离、保存类型、未知字段、校验、菜单、正则、媒体库弹窗、重复事件、重新挂载、缓存恢复';
    } catch (error) {
        report.textContent = 'FAIL：' + error.message;
    }
};
