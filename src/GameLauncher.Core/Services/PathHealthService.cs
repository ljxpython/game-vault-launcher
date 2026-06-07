using GameLauncher.Core.Importing;
using GameLauncher.Core.Models;

namespace GameLauncher.Core.Services;

public sealed class PathHealthService
{
    public GamePathHealth Evaluate(GameListItem? game)
    {
        if (game is null)
        {
            return new GamePathHealth("未选择游戏", string.Empty, false);
        }

        if (string.IsNullOrWhiteSpace(game.FullPath))
        {
            return new GamePathHealth("游戏目录未配置", string.Empty, true);
        }

        var directoryExists = Directory.Exists(game.FullPath);
        if (!directoryExists)
        {
            return new GamePathHealth("游戏目录不存在", game.FullPath, true);
        }

        return game.LaunchType switch
        {
            LaunchTypes.Steam when string.IsNullOrWhiteSpace(game.SteamAppId)
                => new GamePathHealth("Steam AppId 未配置", "当前启动方式为 Steam，但没有 AppId。", true),
            LaunchTypes.Steam
                => new GamePathHealth("Steam 启动已配置", $"AppId: {game.SteamAppId}", false),
            LaunchTypes.Exe when string.IsNullOrWhiteSpace(game.ExePath)
                => new GamePathHealth("本地启动程序未配置", "当前启动方式为本地 exe，但路径为空。", true),
            LaunchTypes.Exe when !File.Exists(game.ExePath)
                => new GamePathHealth("本地启动程序不存在", game.ExePath ?? string.Empty, true),
            LaunchTypes.Exe
                => new GamePathHealth("本地启动已配置", game.ExePath ?? string.Empty, false),
            LaunchTypes.Folder
                => new GamePathHealth("目录启动可用", game.FullPath, false),
            LaunchTypes.Emulator
                => new GamePathHealth("模拟器启动尚未实现", "当前条目需要后续维护批次补完整。", true),
            _ => new GamePathHealth("未配置启动方式", "可以编辑条目或执行重扫启动配置。", true)
        };
    }
}
