# 地图地名审核范围

原图上的一次标注以缩放与完整世界像素字框识别。有名字的地点、独立高程、原图符号、尚未归属的可见像素分别计数。一个地名可能跨数张瓦片，或在不同缩放重复出现。逐项审核可由原图位置、原文、中文及正式数据标识回查。

## 样本来源

- 97 张原图的初次冻结记录包含 321 个缺失的同缩放地名。先行恢复 83 个后，得到此前所称的“238 处”。重复落到相邻瓦片的同一印次在这里计一次。
- 原先有另外 10 个字形或地点身份需要核对。复查中心瓦片与同级八邻后，先确认 3 处额外缺口和 1 处已有显示，余下 6 段残字经复核归入 5 个同级标注。这些状态独立于上述 238 处。
- 150 张空白样本来自另一组原图。相邻瓦片的重复观察与旧缺口交集都按印次核回。孤立高程、无法核名的峰点编号和残字保留各自类别。

逐项补回记录按可追溯的原图或成员身份整理，各片原先未归属的像素另表列出处理结果。[逐项补回记录](MAP_LABEL_RESTORATIONS.csv) · [30 张原图像素归属](MAP_LABEL_REVIEW_QUEUE.csv)

## 本次动态显示

原 238 个缺口中恢复 237 个。原先另列的 10 项中，3 个地名加上 6 段残字对应的 5 个地名，共补回 8 个印次。加上 150 张空白样本独有的 316 个地名，合计 561 个地名。9 个独立高程另计。补回表共 785 行，含原有的 215 行。每行可按动态标签下标回查实际绘制位置。

此前有 6 个目标的原字框里已经有笔画。逐个静默原绘制对象，证实当时框内是其他地名的文字或引线。本次在相同缩放静默各目标自己的动态标签，以下各处都得到可见的像素差异。

| 原文 | 现绘中文 | 历史框内的其他标注 | 中文实画 XYZ | 动态标签下标 |
| --- | --- | --- | --- | --- |
| Florianópolis | 弗洛里亚诺波利斯 | 帕略萨 | `6/23/37` | 15559 |
| Colima | 科利马 | 科利马州、阿尔瓦雷斯镇的引线 | `7/27/57` | 15560 |
| Tecoman | 特科曼 | 阿尔瓦雷斯镇 | `7/27/57` | 15561 |
| Louxing | 娄星 | 娄底 | `9/415/214` | 15653 |
| Xinxiang | 新乡县 | 南干道 | `9/417/202` | 15661 |
| Lianyungang | 连云港 | 新浦 | `9/425/203` | 15687 |

## 同名城市复核（R109、R110、R112、R113）

对实际同时出墨的 44 对 WWP 城市和同名原图标注，逐项比对原文、译名、坐标及其他级别的归属。在 `reviewed_map.json` 中仅为已确认的 32 个城市追加 35 条按级别生效的 `joins`，依据见 `reviewed_map_evidence.json` 的 `additional_member_approvals`。原图标注位置保持不变。例如 `Cities:904` 在 `9/416/191` 由原图标注 `CNWB18-CNG-041` 显示集宁，十级仍由 WWP 绘制，山东济宁单列。西归浦、江陵、鹿儿岛和釜山的跨片文字要核对两侧。

另有 8 对保持独立。广水街道和应山主城区、两国的诺加莱斯、美国两州的堪萨斯城各占两个级别。辽阳、朝阳各保留另一处原图印字，仅让距市区近的那处承接旧城市。

本轮还核对了先前存疑的 13 对。12 对属于同城印字，包括八级伊兹密特。Natural Earth [居民点表](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/)的 `ne_id=1159135147` 主名为 İzmit，别名为 Kocaeli，与地图原文一致。保留原图排版，把该级的 `Cities:3702` 关联到这一印字。安阳原引的是县级行政区，已依据字框内的[市区点](https://www.geonames.org/1785294/)修正来源。每项判定与其他级别的对应关系可查上述审核表。

第 13 对保留两处。九级 `9/429/191` 的 `Cities:887` 对应[老盘山居民点](https://www.geonames.org/2035513/)，标注 14573 则是新县城，位置与十级 15224「盘山县」相符。两者均写作「盘山」。[双台子区沿革](https://panjin.gov.cn/sites/html/govstzqzf/9087/)和[盘锦市民政局的地名说明](https://mzj.panjin.gov.cn/2017_04/19_18/content-64317.html)可帮助区分原县城和新驻地。至此共保留 9 对独立印字。

继续比对带有「市」等后缀、旧称或异译的印字，确认另 25 处可按级别关联。九级松山市、明石市、北九州市和熊本市都与 WWP 原核名资料中的全称一致，保留原图排版及后缀。熊本市横跨 `9/441/206` 与 `9/442/206`，两侧均须出墨。万县与万州等历史名称仅在已核实的级别采用该级原图标注，WWP 原记录不变。长沙与长沙县等有不同所指的文字仍分别显示。九级胡志明市保留原图两行「胡志明市（西贡）」，六至八级已有的关联保持不变。另在八级 `8/214/106` 保留原图「椒江区」，承接旧版「椒江」。两者同引 [GeoNames 1809061](https://www.geonames.org/1809061/)，[椒江区建制沿革](https://zjjcmspublic.oss-cn-hangzhou-zwynet-d01-a.internet.cloud.zj.gov.cn/jcms_files/jcms1/web2432/site/attach/0/428d9f4a04da482bbffc2d1698b64f82.pdf#page=13)记载了撤市设区的关系。其他级别不变。四轮共增加 52 个城市的 61 组关联。

同一参考点并不必然说明两处文字可以互代。另查到罗峰与招远、东海与陆丰、联合与南岔、光明与洮南、民主与蛟河各共用一个地理参考点。原图与 WWP 分别标注不同层级的地名，保留独立文字。

## 七处缺口的核查结果

| 原图印字 | 九级中文 | 证据与取舍 |
| --- | --- | --- |
| Kipese | 基佩塞 | 联合国安理会报告 S/2019/469 的[英文](https://digitallibrary.un.org/record/3808438/files/S_2019_469-EN.pdf?ln=en#page=22)与[中文](https://digitallibrary.un.org/record/3808438/files/S_2019_469-ZH.pdf?ln=ar#page=22)第 102 段均指卢贝罗附近。 |
| Placer | 普莱瑟 | [中央社驻马尼拉记者的双语地名](https://www.cna.com.tw/news/aopl/202112290384.aspx)与[北苏里高省资料](https://surigaodelnorte.gov.ph/placer/)相符，排除马斯巴特省同名镇。 |
| Yavuzeli | 亚武泽利 | [本省旅游网站](https://visit-gaziantep.com/zh/mekanlar/wei-yu-zai-mei-er-ji-man-he-yu-you-fa-la-di-he-jiao-hui-chu-de-dou-qiao-yan-shi-shang)的地区表与[当地企业县区表](https://hismetal.com.tr/zh/anahtar-teslim-celik-ev/gaziantep)相符。景点地址另作“雅武泽利”。 |
| Kocaköy | 科贾科伊 | [同省县名译例](https://yenidenergenekon.com/zh/bahceli-diyarbakir-bu-milletin-adi-turk-milletidir/)与[建县资料](https://www5.tbmm.gov.tr/tutanaklar/kanunlar_kararlar/kanuntbmmc073/kanuntbmmc07303644.pdf#page=3)相符。原字在 `9/313/196` 有 691 个像素，在 `9/313/197` 只有 21 个。后者计入本次 30 张。 |
| Jastrząb | 亚斯琼布 | **项目音译**。[同地统计代码](https://bdl.stat.gov.pl/bdl/dane/teryt/jednostka/4670)确认城镇身份，按 [GB/T 17693.22—2026](https://openstd.samr.gov.cn/bzgk/std/newGbInfo?hcno=1D56082C56D09A2AF68C72BDAADC7713) 表 1 和 5.1.1 译写。 |
| Mueang Ka Rung | 勐加龙 | **项目音译**。[泰国行政代码 610606](https://standard.thaiwater.net/wp-content/uploads/2024/09/Appendix-D-1-1.pdf#page=170) 与[同址聚落](https://www.openstreetmap.org/node/5338400216/history)指向 เมืองการุ้ง。按 [GB/T 17693.15—2025](https://openstd.samr.gov.cn/bzgk/std/newGbInfo?hcno=90A22CF68EEC5F52A796E794AC72A4D4) 表 1 和 5.1.1 处理专名。 |
| Endinzi | 暂缺 | [聚落点](https://www.openstreetmap.org/node/4416406347)位于乌干达伊辛吉罗区。[卫生部名录](https://library.health.go.ug/file-download/download/public/552#page=55)用 Endinzi，[统计局图表](https://www.ubos.org/wp-content/uploads/publications/2014CensusProfiles/ISINGIRO.pdf#page=18)另作 Endiinzi。尚缺同地中文或可复核的当地语言译写依据。 |

两个项目音译均未查到已发表的同地中文全名，标准给出译写规则。具体音节、地点身份及旁证可从维护证据的 `notes` 和 `attributes` 回查。

## 六段残字的复核

| 原图 XYZ | 实见部分 | 对应中文与依据 | 实画像素 |
| --- | --- | --- | ---: |
| `9/417/201` | Zhan… | [张村](https://www.hnzwfw.gov.cn/410782203000/detail.html?region=410782203000)。十级见 Zhang…，双语点与字带同高。排除偏南的常村。乡、村同名，保留共有专名。 | 317 |
| `9/425/203` | We… | [圩丰](https://gyxzfz.jszwfw.gov.cn/)。十级只见 W，双语点 Weifeng 与估计字宽及基线相符。 | 299 |
| `10/848/407` | …egou | [合沟](https://xyshgz.jszwfw.gov.cn/index.html)。Hegou 与字尾及位置相符，西邻没有开头，界沟偏北。 | 298 |
| `10/858/382` | 北缘 57 个白色像素 | [大屯](https://mzt.ln.gov.cn/mzt/jcxx/2024052709375566660/index.shtml)。北镇市历史双语点与描边中心相符，同版原字透明度轮廓中 Datun 最接近。 | 268 |
| `10/866/375` | 南缘 13 和 6 个白色像素 | [天德](https://zjt.ln.gov.cn/zjt/gsgg/25F75BE629B5465398F42AAAACF2CB26/index.shtml)。两段保留原间距，与同地九级 Tiande 上缘的拟合误差最小。复用九级实体 11991，十级只排一次。 | 325 |

三段白色描边没有可读字母。归属依赖同级或相邻缩放的字形对照、地理位置和独立中文资料，完整原词仍无法从这三段直接复原。维护证据的原文列保留空串，推定的拉丁名称另存。天德的 325 个实画像素中有 322 个落在南邻 `10/866/376`。

## 30 张原图的像素归属

对上次余下的 11,852 个原图非透明像素按行核查，原图指纹和掩码逐片保留。214 个是 21 个已有标签的描边，6,137 个来自 9 个已经显示的城市，4,882 个对应这次补回的 11 个同级标注。余下 619 个属于 Endinzi，仍待译。30 张范围内每个复核像素都只归属一次。

焦作的原字横跨两片，西片 95 个像素、东片 621 个像素。中文由 Cities 第 762 条在东片绘制。李庄与九台的中文均在待查片的西邻。这些地方沿用已有标签。

用相同正式引擎对比 `dfc63a3` 与更新词典。28,700 个验收坐标中 17 张变化，包含 11 张原片和 6 张邻片。逐个隐藏新增标签，测得中文新增 4,766 个可见像素，原有墨迹无变化。原文像素与中文实画像素分别计量。运行时与安装器渲染器在 28,700 个坐标上的 PNG 一致。另用隔离安装目录逐字节比对 30 张原片及 200 张邻片的缓存和真实 HTTP 响应。复跑入口见[动态绘制验收](PLACENAME_LABEL_RENDERING.md)。

本次核查覆盖指定的 30 张及必要旁证。另 150 张空白样本仍有待辨字框和边缘残字，全球各级原版印字总数仍未核定。
