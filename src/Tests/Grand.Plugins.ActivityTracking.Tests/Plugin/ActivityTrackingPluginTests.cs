using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Infrastructure.Plugins;
using Grand.SharedKernel.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Widgets.ActivityTracking;
using TestContext = NUnit.Framework.TestContext;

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
        var pluginPaths = Path.Combine(TestContext.CurrentContext.TestDirectory, CommonPath.AppData, CommonPath.InstalledPluginsFile);
        PluginPaths.Initialize(pluginPaths);

        _settingServiceMock = new Mock<ISettingService>();
        _translateResourceMock = new Mock<IPluginTranslateResource>();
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
