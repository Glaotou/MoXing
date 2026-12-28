# 墨行

墨行是一款面向 Windows 的单行、多行可切换阅读器，重点提供细致、可持久化的阅读与界面设置。

当前版本为 **V1.0.3**，公开内容为阅读器本体，不包含联网授权服务、授权管理器或授权版客户端。

## 功能

- 本地阅读 TXT、EPUB、DOCX、文字版 PDF、MOBI、Markdown 和日志文件
- 按行、整页、滚动、擦除等翻页方式
- 自动翻页、有声朗读和自定义 System.Speech 语音配置
- 我的书架与最近阅读记录
- 章节目录数字模糊筛选、书签管理和跳转查找
- 字体文件导入、字重、字距、段距，以及可调高度、颜色、透明度和字符间隔的下划线
- 自动换行与互斥的“不留空行”连续排版，支持长文快速反向翻页
- 自定义界面配色、日间与黑夜模板
- 可配置页眉、页脚、正文背景边框线、四向进度条与可调透明留白
- 所有不透明度均可选择独立设置或跟随文字透明度
- 可折叠设置面板，并持久保存各面板展开/折叠状态
- 快捷键支持中键、左右键组合、侧键以及鼠标与键盘/修饰键组合
- 主界面隐藏后可保留背景边框线，或显示经过区域、缩放与裁剪调整的自定义图片及可重着色像素图案
- 托盘运行、可自定义托盘右键菜单、窗口依附、窗口穿透、全局滚轮控制和防截屏
- 自定义快捷键与本地持久化设置

## 系统要求

- Windows 10 或 Windows 11，x64
- .NET Framework 4.x
- Windows PowerShell 5.1 或更高版本
- 有声朗读依赖 Windows 已安装的 `System.Speech` 语音

## 构建

在仓库根目录执行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

构建使用 Windows 自带的 `csc.exe`，无需安装 Visual Studio。构建完成后会生成：

- `墨行.exe`
- `build/` 中间产物

发布时仅分发单文件 `墨行.exe`，不再生成便携版目录或 ZIP。

也可以双击 `编译墨行.cmd`；编译成功后会自动启动刚生成的程序。

## 测试

仓库保留了项目测试脚本：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\test.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\test-interaction.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\test-reader-options.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\test-menus.ps1
```

交互测试需要可显示的 Windows 桌面会话，并会创建临时窗口。测试不会使用正式阅读记录。

## 数据位置

阅读进度与设置保存在：

```text
%LOCALAPPDATA%\MoXing
```

源码仓库不包含个人书籍、阅读记录、设置或授权数据库。

## 第三方组件

项目使用了 Html Agility Pack、PdfPig、GlassReader 等第三方组件。对应的许可与版权声明位于 [`licenses/`](licenses/)；这些文件随程序一并分发。

## 赞助

<img src="ER.png" alt="ER" width="260">

## 许可证

项目源码采用 [GNU General Public License v3.0](LICENSE)。第三方组件继续适用各自原始许可。
