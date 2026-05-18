using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Infrastructure.Plugins;
using Grand.SharedKernel.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Widgets.ActivityTracking;

namespace Grand.Plugins.ActivityTracking.Tests.Plugin;

[TestClass]
public class ActivityTrackingPluginTests
{
    private Mock<ISettingService> _settingServiceMock;
    private Mock<IPluginTranslateResource> _translateResourceMock;
    private ActivityTrackingPlugin _plugin;

    [TestInitialize]
    public void Init()
    {
        var pluginPaths = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, CommonPath.AppData, CommonPath.InstalledPluginsFile);
        PluginPaths.Initialize(pluginPaths);

        _settingServiceMock = new Mock<ISettingService>();
        _settingServiceMock.Setup(s => s.SaveSetting(It.IsAny<ActivityTrackingSettings>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        _settingServiceMock.Setup(s => s.DeleteSetting<ActivityTrackingSettings>())
            .Returns(Task.CompletedTask);

        _translateResourceMock = new Mock<IPluginTranslateResource>();
        _translateResourceMock.Setup(t => t.AddOrUpdatePluginTranslateResource(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);
        _translateResourceMock.Setup(t => t.DeletePluginTranslationResource(It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        _plugin = new ActivityTrackingPlugin(
            _settingServiceMock.Object,
            _translateResourceMock.Object);
        _plugin.PluginInfo = new PluginInfo { SystemName = ActivityTrackingDefaults.SystemName };
    }

    [TestMethod]
    public async Task Install_SavesDefaultSettings()
    {
        await _plugin.Install();

        _settingServiceMock.Verify(
            s => s.SaveSetting(It.IsAny<ActivityTrackingSettings>(), It.IsAny<string>()),
            Times.Once);
    }

    [TestMethod]
    public async Task Install_RegistersLocalisationStrings()
    {
        await _plugin.Install();

        _translateResourceMock.Verify(
            t => t.AddOrUpdatePluginTranslateResource(It.IsAny<string>(), It.IsAny<string>()),
            Times.AtLeastOnce);
    }

    [TestMethod]
    public async Task Uninstall_DeletesSettings()
    {
        await _plugin.Uninstall();

        _settingServiceMock.Verify(s => s.DeleteSetting<ActivityTrackingSettings>(), Times.Once);
    }
}
