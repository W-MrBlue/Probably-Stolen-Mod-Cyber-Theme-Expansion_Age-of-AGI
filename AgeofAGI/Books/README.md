# PaperUI 文档编写

游戏基线：0.46D。可阅读物品通过 `Data/story_items.csv` 的 `book_id` 绑定本目录 JSON；书籍 JSON 不设置 `item`，避免重复注册物品。正文文字放在 `Localization/Books/zh.csv` 和 `en.csv`，元素通过 `loc` 引用。原生读取、拖动、缩放、翻页及关闭继续由 PaperUI 负责。

## AI研究入门指南

`ai_research_guide.json` 为十页中英双语图文手册，沿用原生手册的翻页、物品插图、图注和流程箭头组织方式。第1页为封面，ASTAR在页面中心以深蓝色大字显示，下接同色水平分割线与Quorra署名。第2—3页介绍工具、机器与硬件，第4页组件打印，第5—6页编译装配，第7页训练，第8—10页介绍生产、数据抽取、分布式处理和生化用途。特殊代码组件仅作简述，组合配置只提示可能带来额外加成。

正文在本地化表的 `BEGIN/END AI RESEARCH GUIDE` 区块中。插图直接引用现有 `Items` 精灵，底纸、按钮和装配截图通过显式 `age_of_agi:` Paper精灵键引用。设计坐标为314×402，显示尺寸628×804。

所有插图先按素材宽高比计算实际尺寸，再显式居中定位，使插图与图注共用水平中心。原生图片控件的左上角轴心会让 `fit` 模式下的窄图向左偏，因此这里使用保持素材比例的显式矩形。情报生产与生物玩法均在中英说明中标记为正在开发中。

第6页使用用户提供的完整自动编码器截图，原图保存在 `art_src/ai_research_guide/assembly_source.png`。运行图 `Textures/Paper/ai_guide_assembly.png` 等比缩至1048×408像素，使用 `age_of_agi:ai_guide_assembly`，以262×102设计单位全栏居中显示。正式图注为“自动编码器中的装配与编译预览示例”，英文页沿用这张中文游戏截图。截图中的数值是示例，操作规则与需求以当前物品和机器界面为准。

## Astar 内部文件

| 原始中文材料 | 物品及书籍 ID | 当前页数 |
| --- | --- | --- |
| `story_scripts/files/X移交司法审判文件_Astar.txt` | `age_of_agi.doctor_transfer_cancelled` / `doctor_transfer_cancelled` | 5 |
| `story_scripts/files/人事变动公告_Astar.txt` | `age_of_agi.doctor_reappointed` / `doctor_reappointed` | 4 |

两份博士文件的库存图标统一引用 `Textures/Items/astar_docs.png`，物品ID及各自的书籍绑定保持独立。

中文材料保留用户原文。对应的 `.en.md` 为英文译文，段落、标题和列表结构与中文一致。`#` 转为重复公司抬头，`###` 转为章节标题，`**...**` 转为原生 TMP 粗体，`---` 转为分隔线；文件名称提取标题正文，去掉“文件名称：”或“Document title:”标签后整段居中加粗。编号、密级、签发和审批信息使用较小字号。章节标题跟随至少一段正文，最后的文件状态及其依据保持在同一页。

两份文件共享 `Textures/Paper/astar_internal_document_paper.png`，设计坐标为314×402，普通显示为628×804。PNG保留内置image_gen生成的原始分辨率，通过 `designWidth/designHeight` 明确正文坐标；不将正文烘焙进纹理。底材质源图及生成提示词保存在 `art_src/astar_documents/`，仅Runtime纹理随构建部署。

当前底材质为v2：左上角采用 `gpu_core_normal.png` 的官方A星标志（顶部横线、不对称A形双线及回转流星弧线），页眉长横线下移以留开公司名称。原始v1源图保留，当前源图为 `art_src/astar_documents/astar_internal_document_paper_v2.png`，编辑提示词见同目录 `imagegen-edit-v2.md`。

修改中文或英文源文件后，运行一次作者工具生成 Books JSON、本地化分段和布局预览，再执行正常构建：

```powershell
& 'D:\anaconda\python.exe' .\Modding\AgeofAGI\Build\BuildAstarDocuments.py --preview
dotnet build .\Modding\AgeofAGI\Aoa.csproj -c Release --no-restore
```

作者工具需要Pillow，仅在手动编辑文档时使用；正常.NET构建不依赖Python。工具检查中英文段落结构、原文完整覆盖和页面边界，并只替换 Books 本地化表的 `BEGIN/END ASTAR INTERNAL DOCUMENTS` 区块。预览保存在 `art_src/astar_documents/previews/`，使用本机字体近似排版，实际游戏使用原生Noto字体，需在游戏内确认最终呈现。

使用显式 `age_of_agi:` sprite键绑定底材质及关闭、缩放、翻页按钮，避免依赖当前安装缺失的原生PaperAssetCatalog。PNG和本地化更新后均需构建并重启游戏。
