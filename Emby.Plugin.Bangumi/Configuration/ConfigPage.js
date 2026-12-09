define(['baseView', 'emby-scroller', 'emby-select', 'emby-input', 'emby-checkbox', 'emby-button'], function (BaseView) {
    'use strict';

    function View() {
        BaseView.apply(this, arguments);
        var pluginId = "41b59f1b-a6cf-474a-b416-785379cbd856";
        var container = document.querySelector('#bangumiConfigurationPage:not(.hide)');
        var configuration = {};
        let authorizationPopup;

        function serverPrefix() {
            var url = new URL(ApiClient.getUrl('/Bangumi/OAuth'));
            return url.origin + url.pathname.slice(0, -'/Bangumi/OAuth'.length);
        }

        const applicationUrl = ApiClient.getUrl('/Bangumi/OAuth/Application');
        const appId = container.querySelector('#oauth-app-id');
        const secret = container.querySelector('#oauth-app-secret');
        const callback = container.querySelector('#oauth-callback');
        const replace = container.querySelector('#oauth-app-replace');
        const clear = container.querySelector('#oauth-app-clear');
        const applicationStatus = container.querySelector('#oauth-app-status');

        container.querySelector('#oauth-copy').addEventListener('click', async () => {
            if (!callback.value) return;
            try {
                await navigator.clipboard.writeText(callback.value);
                Dashboard.alert('已复制回调地址');
            } catch {
                callback.focus();
                callback.select();
                if (document.execCommand('copy')) Dashboard.alert('已复制回调地址');
            }
        });

        async function loadApplication() {
            replace.disabled = clear.disabled = true;
            const data = await ApiClient.getJSON(ApiClient.getUrl('/Bangumi/OAuth/Application', { prefix: serverPrefix() }));
            callback.value = data.callbackUrl;
            applicationStatus.textContent = data.clientId
                ? '当前 App ID：' + data.clientId + '。保存其他设置会保留此应用。'
                : '当前使用内置应用。若要使用自己的应用，请在 Bangumi 登记下方地址并填写应用凭据。';
            replace.disabled = false;
            clear.disabled = !data.clientId;
        }

        async function updateApplication(action) {
            const data = { action, prefix: serverPrefix() };
            if (action === 'replace') {
                Object.assign(data, { clientId: appId.value.trim(), clientSecret: secret.value.trim() });
            }
            replace.disabled = clear.disabled = true;
            try {
                const response = await ApiClient.fetch({ url: applicationUrl, type: 'POST', contentType: 'application/json', data: JSON.stringify(data) });
                if (response?.ok === false) throw new Error();
                appId.value = secret.value = '';
            } catch {
                Dashboard.alert('应用设置保存失败，请检查管理员权限和服务器连接。');
            }
            await loadApplication();
        }

        container.querySelector('#oauth-app-form').addEventListener('submit', (event) => {
            event.preventDefault();
            if (!replace.disabled) wrapLoading(updateApplication('replace'));
        });
        clear.addEventListener('click', () => {
            Dashboard.confirm('恢复使用默认应用？原自定义应用的绑定将暂停续期。', '清除自定义应用', (confirmed) => {
                if (confirmed) wrapLoading(updateApplication('clear'));
            });
        });

        function windowMessageHandler(e) {
            const pending = authorizationPopup;
            if (!pending || e.source !== pending.window || e.origin !== pending.origin) return;
            if (!pending.relay && e.data === 'BANGUMI-OAUTH-COMPLETE') {
                authorizationPopup = undefined;
                wrapLoading(loadOAuthState());
                return;
            }
            if (!pending.relay || e.data?.type !== 'BANGUMI-OAUTH-RESULT' || e.data.state !== pending.state) return;
            authorizationPopup = undefined;
            pending.window.close();
            if (typeof e.data.code !== 'string' || !e.data.code) {
                Dashboard.alert('Bangumi 授权未完成，请重新授权。');
                return;
            }
            wrapLoading(ApiClient.fetch({
                url: ApiClient.getUrl('/Bangumi/OAuth/Complete'),
                type: 'POST',
                data: { code: e.data.code, state: pending.state },
            }).then((response) => {
                if (response?.ok === false) throw new Error();
                return loadOAuthState();
            }).catch(() => Dashboard.alert('Bangumi 授权未完成，请重新授权。')));
        }

        function loadOAuthState() {
            return ApiClient.getJSON(ApiClient.getUrl('/Bangumi/OAuthState')).then(function (data) {
                if (!data) {
                    container.querySelector('#bangumi-oauth-btn').textContent = '授权登录 Bangumi';
                    container.querySelector('#bangumi-oauth-btn').style.display = '';
                    container.querySelector('#bangumi-oauth-refresh').style.display = 'none';
                    container.querySelector('#bangumi-oauth-delete').style.display = 'none';
                    container.querySelector('.bangumi-user-info .user-avatar').innerHTML = '<span class="material-icons person"></span>';
                    container.querySelector('.bangumi-user-info .user-name').textContent = '未登录';
                    container.querySelector('.bangumi-oauth-status').innerHTML = '';
                    return;
                }
                container.querySelector('#bangumi-oauth-btn').textContent = '重新授权';
                container.querySelector('#bangumi-oauth-btn').style.display = data.applicationChanged ? '' : 'none';
                container.querySelector('#bangumi-oauth-refresh').style.display = data.applicationChanged ? 'none' : '';
                container.querySelector('#bangumi-oauth-delete').style.display = '';
                container.querySelector('.bangumi-user-info .user-avatar').innerHTML = '<img src="' + data.avatar + '" />';
                container.querySelector('.bangumi-user-info .user-name').textContent = data.nickname;
                container.querySelector('.bangumi-user-info .profile-link').href = data.url;
                container.querySelector('.bangumi-oauth-status').innerHTML = '<p><span class="material-icons schedule"></span> 授权时间: ' + new Date(data.effective).toLocaleString() + '</p><p><span class="material-icons more_time"></span> 过期时间: ' + new Date(data.expire).toLocaleString() + '</p>';
            });
        }

        function loadConfiguration() {
            return ApiClient.getPluginConfiguration(pluginId).then(function (config) {
                configuration = config;
                Object.keys(config).forEach(function (configKey) {
                    var element = container.querySelector('#' + configKey);
                    if (!element) return;
                    if (element.type === 'checkbox') {
                        element.checked = config[configKey];
                    } else {
                        element.value = config[configKey];
                    }
                });
            });
        }

        function saveConfiguration() {
            var config = Object.assign({}, configuration);
            var elements = container.querySelector('#bangumiConfigurationForm').querySelectorAll('input,select');
            for (var i = 0; i < elements.length; i++) {
                var element = elements[i];
                if (element.type === 'checkbox') {
                    config[element.id] = element.checked;
                } else {
                    config[element.id] = element.value;
                }
            }
            return wrapLoading(ApiClient.updatePluginConfiguration(pluginId, config)
                .then(Dashboard.processPluginConfigurationUpdateResult));
        }

        function onLoad() {
            window.addEventListener("message", windowMessageHandler);
            wrapLoading(Promise.all([loadConfiguration(), loadApplication(), loadOAuthState(),]));
        }

        function onUnload() {
            secret.value = appId.value = '';
            window.removeEventListener("message", windowMessageHandler);
        }

        function wrapLoading(promise) {
            Dashboard.showLoadingMsg();
            promise.then(Dashboard.hideLoadingMsg, Dashboard.hideLoadingMsg);
        }

        container.addEventListener('viewshow', onLoad);
        container.addEventListener('viewhide', onUnload);

        container.querySelector('#bangumiConfigurationForm').addEventListener('change', saveConfiguration);

        container.querySelector('#bangumi-oauth-btn').addEventListener('click', function (e) {
            e.preventDefault();
            var popup = window.open('', '_blank');
            if (!popup) return Dashboard.alert('浏览器阻止了授权窗口');
            wrapLoading(ApiClient.fetch({
                url: ApiClient.getUrl('/Bangumi/OAuth/Authorization'),
                type: 'POST',
                data: { prefix: serverPrefix() }
            }).then(async function (response) {
                var result = typeof response.json === 'function' ? await response.json() : response;
                if (!result?.url || !result.callbackUrl || !result.state) throw new Error();
                const url = new URL(result.url);
                if (result.relay) {
                    const launch = new URLSearchParams(url.hash.slice(1));
                    launch.set('opener', window.location.origin);
                    url.hash = launch.toString();
                }
                authorizationPopup = {
                    window: popup,
                    origin: new URL(result.callbackUrl).origin,
                    state: result.state,
                    relay: result.relay,
                };
                popup.location.replace(url.href);
            }).catch(function () {
                popup.close();
                Dashboard.alert('无法创建授权会话，请重新打开设置。');
            }));
        });

        container.querySelector('#bangumi-oauth-delete').addEventListener('click', function (e) {
            e.preventDefault();
            Dashboard.confirm('取消后将断开与 Bangumi 的连接，不再同步播放进度', '取消授权', function (confirmed) {
                if (!confirmed) return;
                ApiClient.fetch({url: '/Bangumi/OAuth', type: 'DELETE'})
                    .then(function () {
                        wrapLoading(loadOAuthState());
                    });
            });
        });

        container.querySelector('#bangumi-oauth-refresh').addEventListener('click', function (e) {
            e.preventDefault();
            wrapLoading(ApiClient.fetch({
                url: '/Bangumi/RefreshOAuthToken', type: 'POST'
            })
                .then(function () {
                    loadOAuthState();
                    Dashboard.alert('授权有效期已更新');
                }, function () {
                    Dashboard.alert({title: '错误', message: '续期失败，请尝试重新授权'});
                    container.querySelector('#bangumi-oauth-btn').style.display = '';
                    container.querySelector('#bangumi-oauth-refresh').style.display = 'none';
                }));
        });
    }

    Object.assign(View.prototype, BaseView.prototype);

    View.prototype.onResume = function (options) {
        BaseView.prototype.onResume.apply(this, arguments);
    };

    return View;
});
