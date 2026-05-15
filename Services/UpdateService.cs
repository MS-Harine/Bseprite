using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Storage;

namespace Bseprite.Services
{
    public class UpdateService
    {
        // TODO: 나중에 실제 GitHub 정보로 변경하세요.
        private const string RepoOwner = "ms-harine";
        private const string RepoName = "Bseprite";
        private const string UserAgent = "Bseprite-Update-Checker";

        private readonly HttpClient _httpClient;

        public UpdateService()
        {
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(UserAgent, "1.0"));
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsync()
        {
            try
            {
                string url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
                var response = await _httpClient.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                    return new UpdateCheckResult { IsUpdateAvailable = false };

                var json = await response.Content.ReadAsStringAsync();
                var release = JsonSerializer.Deserialize<GitHubRelease>(json);

                if (release == null || string.IsNullOrEmpty(release.TagName))
                    return new UpdateCheckResult { IsUpdateAvailable = false };

                Version latestVersion = ParseVersion(release.TagName);
                Version currentVersion = GetCurrentVersion();

                if (latestVersion > currentVersion)
                {
                    // 최신 버전의 자산 중 MSIX 또는 EXE 파일 찾기
                    var asset = release.Assets?.FirstOrDefault(a => 
                        !string.IsNullOrEmpty(a.Name) && (
                        a.Name.EndsWith(".msix", StringComparison.OrdinalIgnoreCase) || 
                        a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)));

                    return new UpdateCheckResult
                    {
                        IsUpdateAvailable = true,
                        LatestVersion = release.TagName,
                        Changelog = release.Body,
                        DownloadUrl = asset?.BrowserDownloadUrl
                    };
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Update check failed: {ex.Message}");
            }

            return new UpdateCheckResult { IsUpdateAvailable = false };
        }

        private Version GetCurrentVersion()
        {
            try
            {
                // 패키지 버전 가져오기 (MSIX 배포인 경우)
                var version = Package.Current.Id.Version;
                return new Version(version.Major, version.Minor, version.Build, version.Revision);
            }
            catch
            {
                // 패키지 형태가 아닌 경우 어셈블리 버전 사용
                var version = Assembly.GetExecutingAssembly().GetName().Version;
                return version ?? new Version(1, 0, 0, 0);
            }
        }

        private Version ParseVersion(string tag)
        {
            // 'v1.0.0' 형태에서 'v' 제거
            string versionStr = tag.TrimStart('v');
            if (Version.TryParse(versionStr, out var version))
            {
                return version;
            }
            return new Version(0, 0, 0, 0);
        }
    }

    public class UpdateCheckResult
    {
        public bool IsUpdateAvailable { get; set; }
        public string? LatestVersion { get; set; }
        public string? Changelog { get; set; }
        public string? DownloadUrl { get; set; }
    }

    public class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("body")]
        public string? Body { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubAsset>? Assets { get; set; }
    }

    public class GitHubAsset
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }
    }
}
