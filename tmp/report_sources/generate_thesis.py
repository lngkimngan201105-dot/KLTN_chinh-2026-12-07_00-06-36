from pathlib import Path
from copy import deepcopy
from zipfile import ZipFile
from docx import Document
from docx.shared import Cm, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK, WD_LINE_SPACING
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_CELL_VERTICAL_ALIGNMENT
from docx.enum.style import WD_STYLE_TYPE
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

ROOT = Path(__file__).resolve().parents[2]
REFERENCE = ROOT / "tmp" / "report_sources" / "bieu_mau_khoa_luan.docx"
OUT = ROOT / "output" / "Bao_cao_KLTN_Mo_phong_cuu_ho_do_thi_Unity.docx"
ASSETS = ROOT / "output" / "report_assets"
WORK = ROOT / "tmp" / "report_sources"
TOPIC = "XÂY DỰNG TRÒ CHƠI MÔ PHỎNG ỨNG PHÓ SỰ CỐ CHÁY TRONG ĐÔ THỊ BẰNG UNITY"

def set_font(run, name="Times New Roman", size=13, bold=None, italic=None):
    run.font.name=name; run.font.size=Pt(size); run.font.color.rgb=RGBColor(0,0,0)
    if bold is not None: run.bold=bold
    if italic is not None: run.italic=italic
    rpr=run._element.get_or_add_rPr(); rf=rpr.get_or_add_rFonts()
    for key in ("ascii","hAnsi","eastAsia","cs"): rf.set(qn("w:"+key),name)

def shade(cell, fill):
    tcPr=cell._tc.get_or_add_tcPr(); shd=tcPr.find(qn("w:shd"))
    if shd is None: shd=OxmlElement("w:shd"); tcPr.append(shd)
    shd.set(qn("w:fill"),fill)

def borders(table, color="808080", size="6"):
    tblPr=table._tbl.tblPr; tb=tblPr.find(qn("w:tblBorders"))
    if tb is None: tb=OxmlElement("w:tblBorders"); tblPr.append(tb)
    for edge in ("top","left","bottom","right","insideH","insideV"):
        e=OxmlElement("w:"+edge); e.set(qn("w:val"),"single"); e.set(qn("w:sz"),size); e.set(qn("w:color"),color); tb.append(e)

def set_cell_margins(cell, top=80, start=90, bottom=80, end=90):
    tc=cell._tc; tcPr=tc.get_or_add_tcPr(); mar=tcPr.first_child_found_in("w:tcMar")
    if mar is None: mar=OxmlElement("w:tcMar"); tcPr.append(mar)
    for k,v in (("top",top),("start",start),("bottom",bottom),("end",end)):
        node=mar.find(qn("w:"+k))
        if node is None: node=OxmlElement("w:"+k); mar.append(node)
        node.set(qn("w:w"),str(v)); node.set(qn("w:type"),"dxa")

def field(paragraph, instr, placeholder=""):
    r=paragraph.add_run(); begin=OxmlElement("w:fldChar"); begin.set(qn("w:fldCharType"),"begin"); r._r.append(begin)
    r=paragraph.add_run(); text=OxmlElement("w:instrText"); text.set(qn("xml:space"),"preserve"); text.text=instr; r._r.append(text)
    r=paragraph.add_run(); sep=OxmlElement("w:fldChar"); sep.set(qn("w:fldCharType"),"separate"); r._r.append(sep)
    if placeholder: set_font(paragraph.add_run(placeholder),size=11)
    r=paragraph.add_run(); end=OxmlElement("w:fldChar"); end.set(qn("w:fldCharType"),"end"); r._r.append(end)

def page_number(section, fmt, start=1):
    sectPr=section._sectPr; num=sectPr.find(qn("w:pgNumType"))
    if num is None: num=OxmlElement("w:pgNumType"); sectPr.append(num)
    num.set(qn("w:fmt"),fmt); num.set(qn("w:start"),str(start))
    section.footer.is_linked_to_previous=False
    p=section.footer.paragraphs[0]; p.alignment=WD_ALIGN_PARAGRAPH.RIGHT; field(p,"PAGE")

def configure_section(s):
    s.page_width=Cm(21); s.page_height=Cm(29.7); s.left_margin=Cm(3.5); s.right_margin=Cm(2)
    s.top_margin=Cm(2.5); s.bottom_margin=Cm(3); s.header_distance=Cm(1.2); s.footer_distance=Cm(1.5)

def clear_body(doc):
    body=doc._element.body
    for child in list(body):
        if child.tag != qn("w:sectPr"): body.remove(child)

def para(doc, text="", align=WD_ALIGN_PARAGRAPH.JUSTIFY, before=0, after=6, first=True, bold=False, italic=False):
    p=doc.add_paragraph(); p.alignment=align; pf=p.paragraph_format
    pf.space_before=Pt(before); pf.space_after=Pt(after); pf.line_spacing=1.5
    if first: pf.first_line_indent=Cm(1.0)
    r=p.add_run(text); set_font(r,bold=bold,italic=italic); return p

def heading(doc, text, level=1, page=False):
    p=doc.add_paragraph(style=f"Heading {level}"); p.alignment=WD_ALIGN_PARAGRAPH.CENTER if level==1 else WD_ALIGN_PARAGRAPH.LEFT
    pf=p.paragraph_format; pf.space_before=Pt(10 if level>1 else 0); pf.space_after=Pt(8); pf.keep_with_next=True
    if page: pf.page_break_before=True
    pPr=p._p.get_or_add_pPr(); outline=pPr.find(qn("w:outlineLvl"))
    if outline is None: outline=OxmlElement("w:outlineLvl"); pPr.append(outline)
    outline.set(qn("w:val"),str(level-1))
    r=p.add_run(text); set_font(r,size=14 if level==1 else 13,bold=True,italic=(level==3)); return p

def bullet(doc, text):
    p=doc.add_paragraph(style="List Bullet"); p.paragraph_format.left_indent=Cm(.8); p.paragraph_format.first_line_indent=Cm(-.5); p.paragraph_format.space_after=Pt(3); p.paragraph_format.line_spacing=1.5
    set_font(p.add_run(text)); return p

def caption(doc, text, above=False):
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.keep_with_next=above; p.paragraph_format.space_before=Pt(4); p.paragraph_format.space_after=Pt(6)
    set_font(p.add_run(text),size=12,italic=True); return p

def figure(doc, filename, cap, width=14.5):
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.keep_with_next=True
    p.add_run().add_picture(str(ASSETS/filename),width=Cm(width)); caption(doc,cap)

def table(doc, cap, headers, rows, widths=None):
    caption(doc,cap,above=True); t=doc.add_table(rows=1,cols=len(headers)); t.alignment=WD_TABLE_ALIGNMENT.CENTER; t.autofit=False
    for j,h in enumerate(headers):
        c=t.rows[0].cells[j]; shade(c,"D9EAF7"); c.vertical_alignment=WD_CELL_VERTICAL_ALIGNMENT.CENTER; set_cell_margins(c)
        p=c.paragraphs[0]; p.alignment=WD_ALIGN_PARAGRAPH.CENTER; set_font(p.add_run(h),size=11,bold=True)
        if widths: c.width=Cm(widths[j])
    for i,row in enumerate(rows):
        cells=t.add_row().cells
        for j,val in enumerate(row):
            c=cells[j]; c.vertical_alignment=WD_CELL_VERTICAL_ALIGNMENT.CENTER; set_cell_margins(c)
            if i%2: shade(c,"F5F9FC")
            p=c.paragraphs[0]; p.alignment=WD_ALIGN_PARAGRAPH.CENTER if j==0 and len(headers)>2 else WD_ALIGN_PARAGRAPH.LEFT
            p.paragraph_format.space_after=Pt(0); p.paragraph_format.line_spacing=1.15; set_font(p.add_run(str(val)),size=10.5)
            if widths: c.width=Cm(widths[j])
    borders(t); doc.add_paragraph().paragraph_format.space_after=Pt(2); return t

def extract_logo():
    with ZipFile(REFERENCE) as z:
        media=[n for n in z.namelist() if n.startswith("word/media/") and not n.endswith("/")]
        if not media: return None
        out=WORK/Path(media[0]).name; out.write_bytes(z.read(media[0])); return out

doc=Document(str(REFERENCE)); clear_body(doc)
for s in doc.sections: configure_section(s)
styles=doc.styles
normal=styles["Normal"]; normal.font.name="Times New Roman"; normal.font.size=Pt(13); normal.font.color.rgb=RGBColor(0,0,0)
normal.paragraph_format.alignment=WD_ALIGN_PARAGRAPH.JUSTIFY; normal.paragraph_format.line_spacing=1.5; normal.paragraph_format.space_after=Pt(6)
for n in (1,2,3):
    name=f"Heading {n}"
    st=styles[name] if name in [x.name for x in styles] else styles.add_style(name,WD_STYLE_TYPE.PARAGRAPH)
    st.font.name="Times New Roman"; st.font.color.rgb=RGBColor(0,0,0); st.font.bold=True; st.font.size=Pt(14 if n==1 else 13)
if "List Bullet" not in [x.name for x in styles]:
    styles.add_style("List Bullet",WD_STYLE_TYPE.PARAGRAPH)
logo=extract_logo()

# Cover pages are intentionally unnumbered.
cover_footer=doc.sections[0].footer
for p in cover_footer.paragraphs:
    for child in list(p._p):
        if child.tag != qn("w:pPr"): p._p.remove(child)

def cover(add_break=True):
    for line in ("BỘ GIÁO DỤC VÀ ĐÀO TẠO","TRƯỜNG ĐẠI HỌC NGUYỄN TẤT THÀNH","KHOA CÔNG NGHỆ THÔNG TIN"):
        p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; set_font(p.add_run(line),size=14,bold=True)
    if logo:
        p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(18); p.add_run().add_picture(str(logo),height=Cm(3.2))
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(22); set_font(p.add_run("KHÓA LUẬN TỐT NGHIỆP"),size=18,bold=True)
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(22); p.paragraph_format.space_after=Pt(24); set_font(p.add_run(TOPIC),size=16,bold=True)
    for label in ("Giảng viên hướng dẫn:  ........................................................","Sinh viên thực hiện:  ..........................................................","MSSV:  ....................................","Khóa:  .....................................","Ngành/Chuyên ngành:  Công nghệ thông tin"):
        p=doc.add_paragraph(); p.paragraph_format.left_indent=Cm(2.5); p.paragraph_format.space_after=Pt(6); set_font(p.add_run(label),size=14,bold=True)
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(36); set_font(p.add_run("TP. HỒ CHÍ MINH, THÁNG 11 NĂM 2026"),size=13,bold=True)
    if add_break: doc.add_page_break()

cover(True); cover(False)
front=doc.add_section(WD_SECTION.NEW_PAGE); configure_section(front); page_number(front,"lowerRoman",1)

heading(doc,"NHIỆM VỤ KHÓA LUẬN TỐT NGHIỆP",1)
table(doc,"Thông tin sinh viên và đề tài",["Nội dung","Thông tin"],[
    ("Họ và tên","................................................................................................"),("MSSV","........................................"),("Chuyên ngành/Lớp","Công nghệ thông tin / ........................................"),("Điện thoại/Email","................................................................................................"),("Tên đề tài",TOPIC.title()),("Giảng viên hướng dẫn","................................................................................................")],[4.2,11.5])
para(doc,"Nhiệm vụ của khóa luận là phân tích, thiết kế và xây dựng một trò chơi mô phỏng đô thị trong Unity, trong đó người dùng theo dõi sự cố cháy, điều phối xe cứu hỏa và xe cứu thương đến vị trí được đánh dấu, quan sát hoạt động giao thông và đánh giá kết quả xử lý theo thời gian. Sản phẩm phải tổ chức được scene đô thị, phương tiện, người đi bộ, hiệu ứng cháy, cơ chế phát hiện vật cản và máy trạng thái của kịch bản cứu hộ.")
para(doc,"Các yêu cầu chính gồm: xây dựng mô hình giao thông có kiểm soát khoảng cách và nút giao; xây dựng kịch bản cứu hộ theo trạng thái; tích hợp hiệu ứng URP, giao diện điều phối và phản hồi trạng thái; kiểm tra cấu hình scene, dữ liệu đầu vào và các nhánh thành công, hết thời gian, bị chặn. Báo cáo trình bày cơ sở lý luận, kiến trúc, thuật toán, quá trình triển khai, phương pháp kiểm thử, kết quả đạt được, hạn chế và hướng phát triển.")
para(doc,"Thời gian thực hiện từ: ........................................ đến: ........................................",first=False)
table(doc,"Xác nhận nhiệm vụ",["TRƯỞNG BỘ MÔN","GIẢNG VIÊN HƯỚNG DẪN"],[ ("(Ký và ghi rõ họ tên)","(Ký và ghi rõ họ tên)") ],[7.8,7.8])

heading(doc,"LỜI CẢM ƠN",1,True)
para(doc,"Tôi xin chân thành cảm ơn Ban Giám hiệu Trường Đại học Nguyễn Tất Thành, Khoa Công nghệ Thông tin và quý thầy cô đã cung cấp kiến thức, môi trường học tập và điều kiện thực hiện khóa luận. Những học phần về lập trình hướng đối tượng, cấu trúc dữ liệu, đồ họa máy tính và phát triển phần mềm là nền tảng trực tiếp để tôi hoàn thành sản phẩm mô phỏng này.")
para(doc,"Tôi trân trọng cảm ơn giảng viên hướng dẫn đã góp ý về phạm vi đề tài, cách tổ chức kiến trúc, phương pháp kiểm thử và hình thức trình bày báo cáo. Các nhận xét trong quá trình thực hiện giúp sản phẩm chuyển từ một scene trình diễn riêng lẻ thành một mô hình có luồng xử lý sự cố, giao thông, người đi bộ và phản hồi rõ ràng cho người sử dụng.")
para(doc,"Tôi cũng cảm ơn gia đình, bạn bè và các bạn cùng lớp đã động viên, hỗ trợ trao đổi kỹ thuật và thử nghiệm ý tưởng. Do thời gian và kinh nghiệm còn hạn chế, báo cáo khó tránh khỏi thiếu sót. Tôi mong nhận được góp ý để tiếp tục hoàn thiện tính đúng đắn, hiệu năng và giá trị ứng dụng của sản phẩm.")

heading(doc,"NHẬN XÉT CỦA GIẢNG VIÊN HƯỚNG DẪN",1,True)
for label in ("1. Hình thức và bố cục","2. Nội dung, phương pháp và kết quả","3. Kết luận"):
    para(doc,label,align=WD_ALIGN_PARAGRAPH.LEFT,first=False,bold=True)
    for _ in range(5): para(doc,"................................................................................................................................................................",first=False,after=5)
para(doc,"TP. Hồ Chí Minh, ngày ...... tháng ...... năm ........",align=WD_ALIGN_PARAGRAPH.RIGHT,first=False)
para(doc,"GIẢNG VIÊN HƯỚNG DẪN\n(Ký và ghi rõ họ tên)",align=WD_ALIGN_PARAGRAPH.RIGHT,first=False,bold=True)

heading(doc,"MỤC LỤC",1,True)
p=doc.add_paragraph(); field(p,'TOC \\o "1-3" \\h \\z \\u',"Mục lục được cập nhật khi mở tài liệu trong Microsoft Word.")
heading(doc,"DANH MỤC VIẾT TẮT VÀ KÝ HIỆU",1,True)
table(doc,"Bảng viết tắt",["Viết tắt","Nghĩa tiếng Anh","Nghĩa tiếng Việt"],[
    ("AI","Artificial Intelligence","Trí tuệ nhân tạo"),("FSM","Finite State Machine","Máy trạng thái hữu hạn"),("GUI","Graphical User Interface","Giao diện người dùng đồ họa"),("NPC","Non Player Character","Nhân vật không do người chơi điều khiển"),("OOP","Object Oriented Programming","Lập trình hướng đối tượng"),("URP","Universal Render Pipeline","Đường ống kết xuất phổ quát"),("VFX","Visual Effects","Hiệu ứng hình ảnh")],[3,6,6.5])
heading(doc,"DANH MỤC BẢNG",1,True)
for x in ["Bảng 1.1. Mục tiêu và tiêu chí hoàn thành","Bảng 2.1. Đối chiếu công nghệ và vai trò","Bảng 2.2. Yêu cầu chức năng","Bảng 2.3. Yêu cầu phi chức năng","Bảng 3.1. Trách nhiệm của các mô đun","Bảng 3.2. Tham số kịch bản cứu hộ","Bảng 3.3. Dữ liệu tuyến giao thông","Bảng 4.1. Môi trường triển khai","Bảng 4.2. Danh mục mã nguồn tự xây dựng","Bảng 4.3. Bộ ca kiểm thử logic","Bảng 4.4. Đánh giá mức độ hoàn thành","Bảng 5.1. Đối chiếu mục tiêu và kết quả"]: para(doc,x,first=False,after=3)
heading(doc,"DANH MỤC HÌNH",1,True)
for x in ["Hình 2.1. Quan hệ giữa mô phỏng, tương tác và phản hồi","Hình 3.1. Kiến trúc logic của sản phẩm","Hình 3.2. Máy trạng thái kịch bản cứu hộ","Hình 3.3. Sơ đồ tuyến giao thông NewMap","Hình 3.4. Trình tự xử lý một ca cháy","Hình 4.1. Quy mô mô đun mã nguồn"]: para(doc,x,first=False,after=3)

body=doc.add_section(WD_SECTION.NEW_PAGE); configure_section(body); page_number(body,"decimal",1)

# CHAPTER 1
heading(doc,"CHƯƠNG 1. GIỚI THIỆU CHUNG VỀ ĐỀ TÀI",1)
heading(doc,"1.1 Lý do chọn đề tài",2)
for t in [
"Đô thị hiện đại là một hệ thống có nhiều thành phần đồng thời tác động lẫn nhau: công trình, đường giao thông, phương tiện, người đi bộ và lực lượng ứng cứu. Khi xảy ra cháy, thời gian phát hiện, khả năng tiếp cận hiện trường và sự phối hợp giữa các phương tiện ảnh hưởng trực tiếp đến kết quả. Một mô hình tương tác theo thời gian thực giúp người học quan sát mối liên hệ này rõ hơn so với mô tả tĩnh bằng văn bản.",
"Trò chơi mô phỏng là môi trường phù hợp để diễn đạt chuỗi sự kiện vì người dùng không chỉ quan sát mà còn đưa ra quyết định. Trong đề tài, quyết định chính là thời điểm điều xe cứu hỏa và xe cứu thương. Hệ thống phản hồi bằng trạng thái phương tiện, đồng hồ đếm ngược, hiệu ứng cháy và kết quả cuối cùng. Nhờ đó, khái niệm điều phối được chuyển thành một nhiệm vụ có mục tiêu, ràng buộc và điều kiện thất bại cụ thể.",
"Unity được lựa chọn vì cung cấp hệ sinh thái tích hợp cho scene 3D, vật lý, hoạt ảnh, giao diện, hiệu ứng hạt và lập trình C#. Dự án hiện có các gói AI Navigation, Universal Render Pipeline, TextMeshPro và các mô đun vật lý cần thiết. Việc triển khai trên một nền tảng thống nhất giảm chi phí ghép nối và cho phép tập trung vào thiết kế logic mô phỏng."]:
    para(doc,t)
heading(doc,"1.2 Bối cảnh và vấn đề nghiên cứu",2)
para(doc,"Nhiều scene đô thị mẫu có hình ảnh tốt nhưng thiếu logic vận hành. Phương tiện thường đứng yên hoặc chạy theo một đường đơn giản; NPC không phản ứng theo trạng thái; sự cố chỉ là một hiệu ứng trực quan. Khoảng trống của đề tài là liên kết các thành phần này thành một kịch bản có thể quan sát, điều khiển và đánh giá. Sản phẩm phải duy trì cảm giác thành phố đang hoạt động trong khi vẫn bảo đảm ca cứu hộ có luồng rõ ràng.")
para(doc,"Vấn đề kỹ thuật được đặt ra gồm bốn nhóm. Thứ nhất, phương tiện phải di chuyển theo tuyến và giữ khoảng cách để hạn chế chồng lấn. Thứ hai, nút giao cần cơ chế đèn và quyền đi qua nhằm tránh nhiều xe chiếm cùng vùng giao cắt. Thứ ba, phương tiện cứu hộ phải phát hiện vật cản trên đường tới ô đỗ. Thứ tư, toàn bộ tình huống phải được biểu diễn bằng trạng thái để kết quả không phụ thuộc vào một chuỗi điều kiện rời rạc khó kiểm soát.")
heading(doc,"1.3 Mục tiêu",2)
table(doc,"Bảng 1.1. Mục tiêu và tiêu chí hoàn thành",["Mã","Mục tiêu","Tiêu chí"],[
    ("M1","Xây dựng scene đô thị có công trình, đường, phương tiện và người đi bộ","Scene NewMap là scene build chính; các nhóm đối tượng được tổ chức riêng."),("M2","Mô phỏng giao thông có tuyến, khoảng cách và nút giao","Có 5 tuyến, 4 nút giao, chu kỳ tín hiệu và kiểm tra vùng chiếm chỗ."),("M3","Xây dựng kịch bản ứng phó cháy có tương tác","Có phát hiện, điều xe, đến hiện trường, dập lửa và trạng thái kết thúc."),("M4","Cung cấp phản hồi trực quan","Có bảng điều phối, bộ đếm, ô đỗ, hiệu ứng cháy và vòi phun."),("M5","Đánh giá logic và khả năng mở rộng","Có bộ ca kiểm thử, phân tích giới hạn và hướng phát triển.")],[1.2,8.8,5.5])
heading(doc,"1.4 Đối tượng và phạm vi",2)
para(doc,"Đối tượng nghiên cứu là kiến trúc và thuật toán của một trò chơi mô phỏng điều phối cứu hộ trong đô thị 3D. Đối tượng triển khai gồm hệ thống giao thông, sự cố cháy tại công trình, hai phương tiện khẩn cấp, NPC đi bộ, giao diện điều phối, phát hiện vật cản và hiệu ứng. Dữ liệu được lấy từ cấu hình scene, prefab và các script C# trong dự án.")
para(doc,"Phạm vi sản phẩm là một kịch bản chơi đơn trên scene NewMap. Người dùng điều xe bằng nút giao diện hoặc phím số; xe đi theo đoạn thẳng từ vị trí xuất phát tới ô đỗ. Hệ thống chưa mô phỏng lan truyền nhiệt, khói theo chất lưu, sức khỏe nạn nhân, mạng lưới máy chủ hoặc bản đồ GIS thực tế. Các giới hạn này được duy trì để bảo đảm đề tài tập trung vào kiến trúc điều phối và tương tác.")
heading(doc,"1.5 Phương pháp thực hiện",2)
for x in ["Khảo sát cấu trúc dự án Unity, scene, package và mã nguồn để xác định dữ liệu đã có.","Mô hình hóa bài toán bằng phân rã mô đun, máy trạng thái hữu hạn, tuyến khép kín và vùng va chạm định hướng.","Cài đặt bằng C# theo vòng đời MonoBehaviour, tách trạng thái nghiệp vụ khỏi phần biểu diễn trực quan khi phù hợp.","Đánh giá bằng kiểm tra cấu hình, phân tích nhánh logic, đối chiếu ca kiểm thử và kiểm tra tính nhất quán giữa scene với mã nguồn."]:
    bullet(doc,x)
heading(doc,"1.6 Ý nghĩa và đóng góp",2)
para(doc,"Đóng góp chính của đề tài là một mô hình tích hợp thay vì các bài thực hành rời rạc. Hệ thống giao thông sử dụng dữ liệu kích thước phương tiện để tính khoảng cách; nút giao có quyền sở hữu tạm thời; kịch bản cứu hộ có trạng thái độc lập; hiệu ứng và giao diện đọc trạng thái để phản hồi. Cách tổ chức này tạo nền tảng có thể mở rộng sang nhiều sự cố, nhiều đơn vị ứng cứu hoặc cơ chế chấm điểm.")
heading(doc,"1.7 Bố cục khóa luận",2)
para(doc,"Chương 1 giới thiệu đề tài. Chương 2 trình bày cơ sở lý luận, công nghệ và yêu cầu. Chương 3 mô tả mô hình lý thuyết, kiến trúc và thuật toán. Chương 4 trình bày triển khai, kiểm thử và đánh giá. Chương 5 tổng kết kết quả, hạn chế và hướng phát triển.")

# CHAPTER 2
heading(doc,"CHƯƠNG 2. CƠ SỞ LÝ LUẬN VÀ NGHIÊN CỨU LIÊN QUAN",1,True)
heading(doc,"2.1 Trò chơi mô phỏng tương tác",2)
para(doc,"Mô phỏng là quá trình xây dựng một mô hình có trạng thái và quy tắc biến đổi nhằm tái hiện một phần hành vi của hệ thống thực. Trong trò chơi mô phỏng, mô hình còn phải tiếp nhận hành động của người dùng, cung cấp phản hồi và xác định mục tiêu. Vì vậy, tính đúng của sản phẩm không chỉ nằm ở hình ảnh mà còn ở quan hệ nhân quả giữa lệnh điều phối, chuyển động phương tiện, thời gian và kết quả.")
para(doc,"Đề tài sử dụng mô phỏng mức khái niệm. Khoảng cách, vận tốc, vùng giao cắt và va chạm được biểu diễn theo đơn vị scene; các lực lượng cứu hộ được rút gọn thành hai phương tiện; quá trình chữa cháy được mô tả bằng bộ đếm và hiệu ứng. Mức trừu tượng này đủ để minh họa quyết định điều phối mà không khẳng định độ chính xác nghiệp vụ của một hệ thống cứu hỏa thực tế.")
figure(doc,"sequence.png","Hình 2.1. Quan hệ tương tác và phản hồi trong một ca cứu hộ",14.5)
heading(doc,"2.2 Nền tảng Unity và vòng đời MonoBehaviour",2)
para(doc,"Unity tổ chức nội dung theo Scene, GameObject và Component. Script kế thừa MonoBehaviour tham gia vòng đời do engine điều khiển: Awake dùng lấy tham chiếu sớm; Start khởi tạo sau khi đối tượng được kích hoạt; Update xử lý logic theo khung hình; FixedUpdate phù hợp cho cập nhật có bước thời gian vật lý; LateUpdate chạy sau Update và thuận lợi khi cần đọc các transform vừa thay đổi. Dự án tận dụng các điểm này để tách giao thông, NPC và kịch bản cứu hộ.")
para(doc,"Scene NewMap là scene được bật trong EditorBuildSettings. Nó chứa camera chính, hệ thống trình diễn thành phố, đối tượng người đi bộ, Emergency Response và Building Fire System. Dữ liệu scene liên kết đến prefab xe, vật liệu URP và hiệu ứng lửa. Cấu trúc component giúp thay đổi tham số trong Inspector mà không sửa thuật toán.")
heading(doc,"2.3 Lập trình C# và thiết kế hướng đối tượng",2)
para(doc,"C# cung cấp lớp, cấu trúc, liệt kê, phạm vi truy cập và generic collection. Trong dự án, các lớp public kế thừa MonoBehaviour là ranh giới với scene; các lớp internal như FireResponse, BuildingFireSchedule và CityTrafficFlow giữ logic thuần. Việc giới hạn phạm vi truy cập giảm bề mặt phụ thuộc và làm rõ thành phần nào được phép sử dụng từ bên ngoài [7], [8].")
para(doc,"Đóng gói được thể hiện qua các thuộc tính chỉ đọc như Status, Remaining và IsFinished; thay đổi trạng thái chỉ xảy ra thông qua Dispatch, Arrive, Block và Advance. Danh sách phương tiện, quyền sở hữu nút giao và dữ liệu tuyến cũng được quản lý bên trong CityTrafficFlow. Đây là nền tảng để kiểm thử logic mà không cần trực tiếp thao tác mọi GameObject.")
heading(doc,"2.4 Universal Render Pipeline và hiệu ứng",2)
para(doc,"URP là đường ống kết xuất có khả năng hỗ trợ nhiều nền tảng và tích hợp hậu kỳ. Dự án dùng URP 14.0.12, vật liệu Lit/Unlit, hiệu ứng hạt lửa và LineRenderer. So với việc tự viết toàn bộ shader, cách dùng pipeline chuẩn giúp thống nhất vật liệu và giảm rủi ro sai khác giữa asset [1], [2].")
para(doc,"EmergencyScenarioSystem còn chuyển các vật liệu Standard của prefab xe sang vật liệu URP tại thời gian chạy. Một Dictionary lưu quan hệ giữa vật liệu nguồn và vật liệu thay thế để tránh tạo bản sao cho từng renderer. Khi đối tượng bị hủy, các vật liệu phát sinh cũng được hủy nhằm hạn chế rò rỉ tài nguyên.")
heading(doc,"2.5 Máy trạng thái hữu hạn",2)
para(doc,"Máy trạng thái hữu hạn biểu diễn hệ thống bằng tập trạng thái rời rạc, biến đầu vào và quy tắc chuyển. Phương pháp này phù hợp với kịch bản cứu hộ vì ở mỗi thời điểm ca cháy chỉ thuộc một pha chính: chờ, điều phối, dập lửa, thành công, hết thời gian hoặc không có đường tới đích. Việc xác định trạng thái cuối giúp giao diện không phải suy đoán từ nhiều cờ boolean.")
para(doc,"NPC_AdvancedFSM áp dụng nguyên lý tương tự cho Idle, Patrol và Chase. Chuyển sang Chase cần thỏa khoảng cách phát hiện, góc nhìn và raycast không bị che. Khi mục tiêu vượt bán kính mất dấu, NPC quay về Patrol. Mô hình này minh họa khả năng mở rộng logic hành vi sang người đi bộ phản ứng với cháy.")
heading(doc,"2.6 Mô hình giao thông rời rạc",2)
para(doc,"Giao thông trong đề tài được mô hình hóa bằng đường tâm khép kín. Mỗi xe có vị trí theo độ dài tích lũy trên tuyến, hướng, chiều dài phía trước, chiều dài phía sau, nửa chiều rộng và vận tốc tối đa. Hàm Sample chuyển khoảng cách một chiều thành tọa độ hai chiều XZ và hướng chuyển động. Các góc tuyến được nội suy để giảm thay đổi hướng đột ngột.")
para(doc,"Khoảng trống phía trước được xác định bằng phép chiếu tương đối lên trục hướng của xe. Vận tốc mục tiêu tuân theo quan hệ v ≤ √(2as), trong đó a là gia tốc hãm và s là quãng trống còn lại. Xe tăng hoặc giảm tốc bằng MoveTowards, sau đó kiểm tra hộp định hướng tại vị trí dự kiến. Cách tiếp cận ưu tiên tính ổn định và khả năng quan sát hơn mô hình động lực học phương tiện chi tiết.")
heading(doc,"2.7 Phát hiện va chạm và tìm đường",2)
para(doc,"Đối với xe cứu hộ, Physics.BoxCastNonAlloc quét một hộp theo hướng di chuyển và ghi kết quả vào mảng có sẵn. Phiên bản NonAlloc tránh cấp phát mảng mới trong mỗi khung hình, phù hợp với đoạn mã được gọi liên tục [4]. Kết quả loại trừ collider thuộc chính phương tiện; nếu vật cản tồn tại liên tục 8 giây, ca cứu hộ chuyển sang RouteBlocked.")
para(doc,"Đối với NPC, NavMeshAgent quản lý đường đi trên bề mặt đã bake. Dự án sử dụng AI Navigation 1.1.7 và có asset NavMesh cho SampleScene. Trong NewMap, người đi bộ chính dùng CharacterController với waypoint để giảm phụ thuộc vào dữ liệu bake, trong khi NPC_AdvancedFSM minh họa đường đi bằng NavMesh ở scene thực hành. Hai cách tiếp cận phục vụ hai mức phức tạp khác nhau [3].")
heading(doc,"2.8 Phân tích công nghệ và giải pháp liên quan",2)
table(doc,"Bảng 2.1. Đối chiếu công nghệ và vai trò",["Thành phần","Vai trò","Lý do lựa chọn"],[
    ("Unity 2022.3.62f3","Engine và trình soạn scene","Phiên bản LTS, phù hợp các asset và package hiện có."),("C#","Logic mô phỏng","Hỗ trợ OOP, collection, type safety và tích hợp trực tiếp với Unity."),("URP 14.0.12","Kết xuất và hiệu ứng","Đồng nhất vật liệu, hỗ trợ đa nền tảng và hậu kỳ."),("AI Navigation 1.1.7","Điều hướng NPC","Cung cấp NavMesh và NavMeshAgent."),("CharacterController","Di chuyển người đi bộ","Kiểm soát đơn giản, không yêu cầu Rigidbody."),("OnGUI","Giao diện thử nghiệm","Triển khai nhanh, hiển thị trực tiếp trạng thái kịch bản.")],[3.4,5.4,6.8])
para(doc,"Các game cứu hỏa thương mại thường tập trung vào điều khiển nhân vật, phương tiện hoặc mô phỏng nghiệp vụ sâu. Ngược lại, scene mẫu thành phố chủ yếu cung cấp asset trình diễn. Đề tài chọn khoảng giữa: mô hình điều phối quy mô nhỏ nhưng liên kết giao thông, sự cố và phản hồi. Điểm mới trong phạm vi dự án là quyền sở hữu nút giao, phân tách trạng thái nghiệp vụ với hiển thị, và cơ chế đánh giá nhiều nhánh kết thúc.")
heading(doc,"2.9 Yêu cầu hệ thống",2)
table(doc,"Bảng 2.2. Yêu cầu chức năng",["Mã","Yêu cầu","Mức"],[("FR01","Hiển thị thành phố, phương tiện và người đi bộ","Bắt buộc"),("FR02","Tạo hoặc kích hoạt sự cố cháy","Bắt buộc"),("FR03","Cho phép điều hai xe bằng phím hoặc nút","Bắt buộc"),("FR04","Phát hiện vật cản và trạng thái không đến được","Bắt buộc"),("FR05","Chỉ dập lửa khi hai xe đã đến","Bắt buộc"),("FR06","Hiển thị thời gian, trạng thái và kết quả","Bắt buộc"),("FR07","Hỗ trợ nhiều vị trí cháy công trình","Mở rộng")],[1.5,10,3])
table(doc,"Bảng 2.3. Yêu cầu phi chức năng",["Mã","Yêu cầu","Tiêu chí"],[("NFR01","Tính nhất quán","Trạng thái giao diện phản ánh FireResponse."),("NFR02","Hiệu năng","Hạn chế cấp phát trong cập nhật thường xuyên; dùng NonAlloc."),("NFR03","Khả dụng","Lệnh điều phối rõ, phản hồi bằng chữ và màu."),("NFR04","Bảo trì","Tách mô đun, serialize tham số và kiểm tra dữ liệu đầu vào."),("NFR05","Khả năng mở rộng","Có thể thêm vị trí cháy, xe hoặc nhánh trạng thái.")],[1.5,6.2,6.8])
heading(doc,"2.10 Kết luận chương",2)
para(doc,"Chương 2 đã xác định nền tảng của giải pháp: Unity và C# quản lý scene và logic; URP đảm nhận trình diễn; FSM kiểm soát kịch bản; tuyến khép kín và hộp định hướng điều khiển giao thông; BoxCast và NavMesh hỗ trợ cảm nhận môi trường. Các yêu cầu trên là đầu vào trực tiếp cho thiết kế ở Chương 3.")

# CHAPTER 3
heading(doc,"CHƯƠNG 3. MÔ HÌNH LÝ THUYẾT VÀ THIẾT KẾ GIẢI PHÁP",1,True)
heading(doc,"3.1 Kiến trúc tổng thể",2)
para(doc,"Giải pháp được tổ chức theo kiến trúc component và điều phối sự kiện theo khung hình. Scene NewMap là lớp tích hợp. Mỗi hệ thống chịu trách nhiệm một miền: giao thông, cháy công trình, kịch bản cứu hộ, NPC, vật lý và trình diễn. Giao diện không sửa trực tiếp transform mà phát lệnh vào FireResponse; lớp biểu diễn đọc trạng thái để bật hiệu ứng, di chuyển xe và cập nhật thông báo.")
figure(doc,"architecture.png","Hình 3.1. Kiến trúc logic của sản phẩm",14.8)
table(doc,"Bảng 3.1. Trách nhiệm của các mô đun",["Mô đun","Trách nhiệm","Đầu ra"],[("DemoTrafficSystem","Tìm xe trong scene, đo kích thước, cập nhật bánh và thân xe","Transform phương tiện"),("CityTrafficFlow","Tuyến, vận tốc, khoảng cách, đèn và quyền nút giao","Trạng thái Car"),("EmergencyScenarioSystem","Tích hợp input, xe cứu hộ, vật cản, hiệu ứng và GUI","Diễn biến ca cháy"),("FireResponse","Luật chuyển trạng thái và bộ đếm","Phase, Remaining"),("BuildingFireSystem","Lập lịch nhiều điểm cháy và nhãn theo camera","Hiệu ứng, danh sách tòa"),("CityPedestrianNPC","Đi bộ waypoint và hoạt ảnh","Transform, Animator"),("NPC_AdvancedFSM","Cảm biến và hành vi Idle/Patrol/Chase","Đích NavMesh")],[4,6.5,4.5])
heading(doc,"3.2 Thiết kế trường hợp sử dụng",2)
para(doc,"Tác nhân chính là người chơi. Trường hợp sử dụng bắt đầu khi scene được nạp và hệ thống ở trạng thái theo dõi. Sau 2 giây, cháy xuất hiện, hai ô đỗ được đánh dấu và đồng hồ 60 giây bắt đầu. Người chơi có thể điều từng xe theo thứ tự bất kỳ. Hệ thống tự di chuyển xe, phát hiện vật cản và xác nhận xe đến đích. Khi cả hai xe đến, vòi phun hoạt động trong 7 giây và kết quả thành công được ghi nhận.")
para(doc,"Các luồng thay thế gồm: người chơi không điều đủ hai xe trước khi hết giờ; một xe bị vật cản liên tục ít nhất 8 giây; prefab hoặc tham chiếu cấu hình không hợp lệ khiến hệ thống tự vô hiệu hóa để tránh lỗi lan truyền. Với BuildingFireSystem, luồng mở rộng là ba vị trí cháy xuất hiện theo khoảng thời gian và có thể được ClearFire để tái sử dụng vị trí.")
heading(doc,"3.3 Thiết kế máy trạng thái cứu hộ",2)
figure(doc,"fire_fsm.png","Hình 3.2. Máy trạng thái hữu hạn của kịch bản cứu hộ",15)
table(doc,"Bảng 3.2. Tham số kịch bản cứu hộ",["Tham số","Giá trị","Ý nghĩa"],[("AlertDelay","2 s","Thời gian theo dõi trước khi phát hiện cháy."),("ResponseTime","60 s","Ngân sách thời gian cho toàn bộ phản ứng."),("SuppressionTime","7 s","Thời gian phun nước liên tục để hoàn tất."),("VehicleSpeed","7 đơn vị/s","Tốc độ tiến tối đa của xe cứu hộ."),("BlockedTime","8 s","Ngưỡng xác định xe không tới được."),("Obstacle buffer","24 hit","Số kết quả BoxCast tái sử dụng.")],[4,3,8])
para(doc,"FireResponse tách khỏi MonoBehaviour để phần nghiệp vụ không phụ thuộc trực tiếp vào scene. Mảng vehicles có hai phần tử và mỗi phần tử ở Ready, EnRoute, Arrived hoặc Blocked. Dispatch chỉ hợp lệ trong pha Dispatch và với xe Ready. Arrive chỉ chấp nhận xe EnRoute; khi cả hai phần tử là Arrived, pha chuyển sang Suppressing. Block chuyển ngay toàn hệ thống sang RouteBlocked.")
para(doc,"Trong Advance, trạng thái kết thúc được kiểm tra trước để ngăn thay đổi tiếp. Ở Waiting, biến waiting tăng đến AlertDelay. Ở Suppressing, thuật toán so sánh thời gian còn cần để dập xong với Remaining và deltaTime; điều này cho phép xác định thành công chính xác ngay cả khi một khung hình vượt qua mốc kết thúc. Sau cùng Remaining giảm và chạm 0 tạo TimedOut.")
heading(doc,"3.4 Thiết kế giao thông",2)
figure(doc,"traffic_routes.png","Hình 3.3. Sơ đồ năm tuyến và bốn nút giao trong NewMap",13.5)
table(doc,"Bảng 3.3. Dữ liệu tuyến giao thông",["Tuyến","Các góc chính","Đặc điểm"],[("Perimeter counter-clockwise","(54,-69), (54,69), (-54,69), (-54,-69)","Vòng ngoài ngược chiều kim đồng hồ."),("Perimeter clockwise","(-50,-65), (-50,65), (50,65), (50,-65)","Vòng trong thuận chiều kim đồng hồ."),("Central north","(-54,-69), (-5.85,-69), (-5.85,69), (-54,69)","Vòng trung tâm phía bắc."),("Central south","(-50,-65), (-50,65), (-10.8,65), (-10.8,-65)","Vòng trung tâm phía nam."),("West connector","(-54,-69), (-5.85,-69), (-5.85,24.05), (-54,24.05)","Kết nối khu vực phía tây.")],[3.7,7.3,4])
heading(doc,"3.4.1 Ánh xạ phương tiện vào tuyến",3)
para(doc,"Khi khởi tạo, hệ thống duyệt các transform con có tên thuộc tập Car_06, Car_13, Car_16, Car_19, Futuristic_Car_1 và Van. Bounds của các renderer được chiếu về trục trước, phải của thân xe để suy ra front, rear và halfWidth. Vị trí ban đầu được chiếu lên các đoạn của tuyến; sai số khoảng cách và hướng quyết định tuyến phù hợp. Nếu spawn nằm trong nút giao hoặc trùng xe khác, vị trí được lùi từng 0,5 đơn vị đến khi hợp lệ.")
heading(doc,"3.4.2 Điều khiển khoảng cách và vận tốc",3)
para(doc,"FollowingGap tìm xe cùng hướng phía trước trong phạm vi 20 đơn vị, đồng thời loại xe ở làn khác bằng khoảng cách theo trục phải. Khoảng trống khả dụng bằng giá trị nhỏ nhất giữa khoảng cách theo xe trước và khoảng cách tới vạch dừng nếu chưa có quyền qua nút. Tốc độ mục tiêu là min(vmax, √(2as)); gia tốc 2,5 và hãm 5 đơn vị/s² tạo chuyển động có tăng giảm tốc thay vì dừng tức thời.")
heading(doc,"3.4.3 Quyền nút giao và tín hiệu",3)
para(doc,"Mỗi Junction chỉ có một Owner. Xe bắt đầu tiếp cận trong phạm vi 7 đơn vị và được ghi thứ tự chờ bằng stepNumber. Xe chỉ được cấp Reservation nếu đèn xanh theo hướng, khoảng trống sau nút đủ cho toàn bộ thân xe và khoảng cách với xe trước không xung đột. Chu kỳ tín hiệu 24 giây gồm 8 giây xanh cho hướng bắc nam, 2 giây chuyển tiếp, 2 giây đỏ toàn bộ, sau đó 8 giây xanh cho hướng đông tây và phần đỏ còn lại.")
heading(doc,"3.4.4 Phát hiện chồng lấn",3)
para(doc,"Mỗi Car có Box định hướng với tâm, trục dọc, nửa chiều dài và nửa chiều rộng. Hàm Overlaps dùng định lý trục phân tách trên bốn trục: trục của hộp A, trục phải của A, trục của B và trục phải của B. Nếu tồn tại một trục mà khoảng cách tâm lớn hơn tổng hình chiếu và khoảng an toàn, hai hộp không chồng lấn. Kiểm tra nhanh bằng bình phương khoảng cách được thực hiện trước để giảm số phép chiếu.")
heading(doc,"3.5 Thiết kế sự cố cháy công trình",2)
para(doc,"BuildingFireSystem nhận đúng ba Site được sắp theo ID 1 đến 3. ValidSites kiểm tra camera, prefab, số lượng, ID liên tiếp, transform không rỗng và không trùng tòa. BuildingFireSchedule lưu mảng burning, số điểm đang cháy và mốc nextIgnition. Khi đủ khoảng thời gian, một vị trí chưa cháy được chọn ngẫu nhiên theo chỉ số của tập còn trống; khi tất cả đang cháy, lịch được đẩy tới mốc tương lai mà không tạo vòng lặp vô hạn.")
para(doc,"Hiệu ứng được đặt tại TransformPoint(fireOffset), gom dưới effectsRoot và nhân scale. OnGUI chiếu labelOffset của mỗi tòa từ thế giới sang màn hình, bỏ qua nhãn ở sau camera hoặc ngoài khung. Tòa đang cháy đổi màu nhãn và danh sách trạng thái hiển thị ở góc. ClearFire hủy hiệu ứng, cập nhật lịch và cho phép vị trí xuất hiện lại ở các chu kỳ sau.")
heading(doc,"3.6 Thiết kế xe cứu hộ và phát hiện vật cản",2)
para(doc,"Mỗi EmergencyVehicle gồm thân xe, vị trí Bay, LineRenderer đánh dấu và thời gian BlockedFor. Phương tiện quay theo hướng từ start tới bay. MoveVehicle tính quãng đi của khung hình bằng min(VehicleSpeed × deltaTime, remaining), thực hiện BoxCast theo hướng trước rồi mới MoveTowards. Nếu không có vật cản, bộ đếm chặn về 0; nếu vị trí đích được chạm, FireResponse.Arrive được gọi.")
para(doc,"BoxCast dùng tâm cao hơn mặt đường 1,15; half extents là (1,12; 0,6; 2,35); khoảng quét bằng bước đi cộng 0,25. Kích thước này đại diện cho thể tích xe và vùng đệm nhỏ. Việc dùng Physics.SyncTransforms trước khi quét bảo đảm collider của giao thông vừa được cập nhật trong Update phản ánh vị trí hiện tại.")
heading(doc,"3.7 Thiết kế NPC",2)
para(doc,"CityPedestrianNPC sử dụng tuyến waypoint và CharacterController. NPC chọn điểm bắt đầu ngẫu nhiên, đi qua tuyến theo cơ chế ping-pong, dừng 1,5 giây cộng nhiễu ngẫu nhiên tại mỗi điểm và quay bằng RotateTowards. Animator nhận Vert bằng 0 hoặc 1; root motion tắt để chuyển động do controller quyết định. Giải pháp tạo hoạt động nền nhẹ và ổn định.")
para(doc,"NPC_AdvancedFSM dùng ba trạng thái. Sensor kết hợp bán kính phát hiện 10, bán kính mất dấu 13, góc nhìn 90 độ và raycast theo obstacleMask. Khi tuần tra, NavMeshAgent đi lần lượt qua patrolPoints; đến điểm thì quay về Idle. Khi thấy người chơi, agent chuyển sang Chase. Màu renderer xanh, vàng, đỏ hỗ trợ quan sát trạng thái khi thử nghiệm.")
heading(doc,"3.8 Thiết kế giao diện và phản hồi",2)
para(doc,"Giao diện cứu hộ được dựng bằng GUILayout trong vùng 420 × 230 và tự co theo màn hình. Nội dung gồm tên hệ thống, thông báo sự cố, hướng dẫn phím, hai nút điều xe và số ca thành công. Nút chỉ bật khi pha là Dispatch và xe tương ứng còn Ready. Nhãn xe phân biệt chờ lệnh, đang đến, đã đến, không đến được hoặc đã dừng.")
para(doc,"Phản hồi trực quan gồm ô đỗ đỏ và xanh, khối đèn nhận diện trên nóc xe, hiệu ứng lửa và LineRenderer mô phỏng vòi phun. Vòi phun có 12 điểm; mỗi điểm nội suy từ xe cứu hỏa đến điểm cháy và cộng độ cao sin(πt) để tạo quỹ đạo cong. Khi thành công, hiệu ứng cháy bị hủy; khi lỗi, hệ thống giữ trạng thái để người dùng nhận biết nguyên nhân.")
figure(doc,"sequence.png","Hình 3.4. Trình tự xử lý một ca cháy",14.5)
heading(doc,"3.9 Kiểm soát dữ liệu và lỗi",2)
para(doc,"Các hệ thống quan trọng kiểm tra dữ liệu ở OnEnable hoặc Start. Nếu thiếu camera, prefab, vật liệu, công trình hoặc tuyến không hợp lệ, component ghi lỗi và tự vô hiệu hóa. Thuộc tính Min trong Inspector hạn chế giá trị âm hoặc quá nhỏ. DisallowMultipleComponent ngăn gắn trùng hệ thống trên cùng GameObject. Các biện pháp này biến lỗi cấu hình thành lỗi rõ ràng thay vì NullReference ở giữa kịch bản.")
heading(doc,"3.10 Kết luận chương",2)
para(doc,"Thiết kế đã mô tả toàn bộ chuỗi từ input đến kết quả, đồng thời chỉ ra dữ liệu, ràng buộc và thuật toán của từng mô đun. Cấu trúc tách FireResponse, BuildingFireSchedule và CityTrafficFlow khỏi phần hiển thị giúp dễ phân tích và mở rộng. Chương 4 trình bày cách các thiết kế này được cài đặt trong dự án và được đánh giá.")

# CHAPTER 4
heading(doc,"CHƯƠNG 4. MÔ HÌNH THỰC NGHIỆM TRIỂN KHAI VÀ ĐÁNH GIÁ",1,True)
heading(doc,"4.1 Môi trường triển khai",2)
table(doc,"Bảng 4.1. Môi trường triển khai",["Hạng mục","Phiên bản/Cấu hình"],[("Unity Editor","2022.3.62f3 LTS"),("Ngôn ngữ","C# trên API tương thích .NET Standard của Unity"),("Render pipeline","Universal Render Pipeline 14.0.12"),("AI Navigation","1.1.7"),("Scene build","Assets/Scenes/NewMap.unity"),("Độ phân giải cấu hình","1920 × 1080"),("Input","Both - hỗ trợ hệ thống input cũ và mới"),("Nền tảng mục tiêu","Standalone; cấu hình dự án có mô đun Android và WebGL")],[5.5,10])
para(doc,"Dự án được quản lý bằng cấu trúc Unity chuẩn gồm Assets, Packages và ProjectSettings. `manifest.json` khai báo các package; `ProjectVersion.txt` cố định phiên bản editor; `EditorBuildSettings.asset` chỉ bật NewMap. Cách cố định này giúp người khác mở đúng scene chính và giảm nhầm lẫn với scene minh họa của asset bên thứ ba.")
heading(doc,"4.2 Tổ chức tài nguyên",2)
para(doc,"Tài nguyên môi trường lấy từ Cartoon City Free; nhân vật từ Creative Characters Free; xe từ Toon Vehicles Free; hiệu ứng cháy từ Free Fire VFX URP. Các thư mục bên thứ ba được giữ riêng, còn logic của đề tài đặt trong Assets/Scripts. Scene NewMap tích hợp các prefab, vật liệu và component. Việc phân tách giúp nhận diện rõ phần tự xây dựng và phần tái sử dụng.")
figure(doc,"code_metrics.png","Hình 4.1. Quy mô các mô đun mã nguồn tự xây dựng",14)
table(doc,"Bảng 4.2. Danh mục mã nguồn tự xây dựng",["Tệp","Dòng","Chức năng"],[("DemoTrafficSystem.cs","543","Luồng giao thông, tuyến, nút giao và hộp va chạm."),("EmergencyScenarioSystem.cs","412","Kịch bản cứu hộ, phương tiện, giao diện và hiệu ứng."),("BuildingFireSystem.cs","218","Lập lịch ba điểm cháy và nhãn giám sát."),("NPC_AdvancedFSM.cs","149","FSM cảm biến, tuần tra và truy đuổi."),("CityPedestrianNPC.cs","120","Người đi bộ waypoint và hoạt ảnh."),("MovingObstacle.cs","31","Vật cản chuyển động ping-pong."),("PlayerController.cs","21","Điều khiển nhân vật theo hai trục.")],[5.7,1.6,8.2])
heading(doc,"4.3 Cài đặt hệ thống giao thông",2)
para(doc,"DemoTrafficSystem tự phát hiện các model xe theo tên thay vì yêu cầu khai báo thủ công từng đối tượng. Trong AddVehicle, hệ thống thu thập wheel transform, tính bounds theo trục thân, ánh xạ xe vào CityTrafficFlow và lưu VehicleVisual. FixedUpdate loại xe đã bị hủy hoặc tắt, gọi Step với fixedDeltaTime, sau đó cập nhật transform và góc quay bánh dựa trên quãng đường đi được.")
para(doc,"CityTrafficFlow khởi tạo năm Route và bốn Junction đúng theo tọa độ NewMap. Mỗi Route sinh các điểm trung gian quanh góc để tạo đường cong, tính distances tích lũy và xác định Pass khi đoạn tuyến đi qua Junction. Từ dữ liệu này, NextPass tìm lần giao cắt kế tiếp; Forward và Wrap xử lý tuyến khép kín; Project tìm vị trí gần nhất của spawn trên tuyến.")
para(doc,"Quy tắc cấp Reservation được thực hiện trước bước di chuyển để tất cả xe có cùng ảnh chụp trạng thái chờ. Xe có WaitStarted nhỏ nhất được ưu tiên nếu đèn xanh và lối ra đủ chỗ. Khi ClearanceRemaining giảm về 0, Junction.Owner được giải phóng. Thiết kế tránh trường hợp xe vừa chạm lối ra đã nhường quyền khi phần đuôi vẫn nằm trong giao lộ.")
heading(doc,"4.4 Cài đặt kịch bản cứu hộ",2)
para(doc,"Start xác định bounds tổng của công trình, chọn firePoint ở cạnh trái với độ cao 55%, đặt camera quan sát, tạo vật liệu đỏ và xanh, sinh hai xe và tạo vòi phun. Các tham chiếu được serialize gồm camera, tòa nhà, prefab lửa, xe cứu hỏa, xe cứu thương, vật liệu URP và bốn tọa độ start/bay. ValidRoute yêu cầu start và bay cùng độ cao và cách nhau đủ xa.")
para(doc,"LateUpdate được dùng vì giao thông đã cập nhật transform trong Update. Sau khi gọi response.Advance, hệ thống phát hiện chuyển pha Waiting sang Dispatch để tạo hiệu ứng và bật marker. Khi có xe EnRoute, Physics.SyncTransforms được gọi rồi MoveVehicle cho từng xe. Khi Suppressing, waterStream bật và được tính lại. Khi vào trạng thái kết thúc, marker tắt; riêng thành công thì hiệu ứng cháy bị hủy.")
heading(doc,"4.5 Cài đặt sự cố nhiều tòa",2)
para(doc,"BuildingFireSchedule dùng nextIgnition thay vì coroutine. Nếu elapsed vượt nhiều chu kỳ, vòng while xử lý các mốc bị bỏ qua một cách xác định. Khi mọi điểm đều cháy, công thức Floor((elapsed - nextIgnition)/interval)+1 nhảy trực tiếp qua số mốc cần thiết. Cách làm tránh lặp quá nhiều và giữ lịch tương đối ổn định khi frame bị trễ.")
para(doc,"Ở tầng trình diễn, effects có cùng chỉ số với sites. Mỗi hiệu ứng được đặt tên `Building fire id`, gom dưới một root để dọn dẹp tập trung. UpdateActiveBuildings tạo chuỗi danh sách bằng StringBuilder. OnDisable hủy root, xóa mảng và lịch. OnDrawGizmosSelected vẽ điểm đặt lửa để người thiết kế kiểm tra offset ngay trong editor.")
heading(doc,"4.6 Cài đặt người đi bộ và NPC",2)
para(doc,"CityPedestrianNPC cấu hình CharacterController cao 1,8, bán kính 0,32, center 0,9 và step offset 0,25. Khi tới waypoint trong 0,45 đơn vị, NPC đổi mục tiêu, dừng và đảo chiều ở hai đầu tuyến. Gravity được áp dụng cả khi dừng. Tốc độ đi mặc định 1,15 và quay 180 độ/s phù hợp với quy mô scene.")
para(doc,"NPC_AdvancedFSM lưu player, patrolPoints và obstacleMask qua Inspector. EvaluateSensors thực hiện ba lớp lọc từ rẻ đến đắt: khoảng cách, góc và raycast. Cấu trúc này tránh raycast khi mục tiêu ở xa hoặc ngoài trường nhìn. Trong HandlePatrol, agent chỉ đổi điểm khi path đã sẵn sàng và remainingDistance dưới 0,5.")
heading(doc,"4.7 Thiết kế kiểm thử",2)
para(doc,"Do sản phẩm gồm cả logic thuần và tích hợp scene, kiểm thử được chia thành ba tầng. Tầng cấu hình kiểm tra phiên bản, package, scene build và tham chiếu bắt buộc. Tầng logic xét từng nhánh của FireResponse, BuildingFireSchedule và CityTrafficFlow. Tầng tích hợp quan sát phản hồi giữa input, transform, vật lý, hiệu ứng và giao diện. Trong phạm vi báo cáo, kết quả định lượng hiệu năng không được suy diễn khi chưa có phiên chạy đo ổn định.")
table(doc,"Bảng 4.3. Bộ ca kiểm thử logic",["Mã","Tiền điều kiện và thao tác","Kết quả mong đợi","Đánh giá tĩnh"],[("TC01","Khởi tạo FireResponse, Advance < 2 s","Vẫn Waiting","Đạt theo điều kiện waiting < alertDelay."),("TC02","Advance đến 2 s","Chuyển Dispatch, Remaining = 60","Đạt theo nhánh khởi tạo thời gian."),("TC03","Dispatch xe 0 và 1, gọi Arrive cho cả hai","Chuyển Suppressing","Đạt theo kiểm tra hai Arrived."),("TC04","Suppression đạt 7 s trước khi hết giờ","Succeeded, CompletedCount = 1","Đạt theo timeToFinish."),("TC05","Remaining giảm về 0","TimedOut","Đạt theo nhánh Remaining <= 0."),("TC06","Block một xe EnRoute","RouteBlocked","Đạt theo Block."),("TC07","Lập lịch 3 vị trí chưa cháy","Mỗi mốc chọn một vị trí khác","Đạt do chỉ đếm phần tử false."),("TC08","Clear ID ngoài 1..3 hoặc chưa cháy","Trả false, không đổi active","Đạt theo guard clause."),("TC09","Xe chưa có Reservation gặp đèn đỏ","Dừng trước vạch","Đạt theo available=min(gap, stopGap)."),("TC10","Nút giao đã có Owner","Không cấp xe thứ hai","Đạt theo kiểm tra Owner != null."),("TC11","BoxCast gặp collider khác xe","Tăng BlockedFor","Đạt theo HasObstacle."),("TC12","Thiếu prefab hoặc camera","Component tự vô hiệu hóa","Đạt theo kiểm tra Start/OnEnable.")],[1.2,5.5,4.7,4.2])
heading(doc,"4.8 Phân tích kết quả",2)
para(doc,"Phân tích cấu trúc cho thấy dự án đã có đủ các khối cần thiết của kịch bản: scene build duy nhất, hệ thống cứu hộ, hệ thống cháy nhiều tòa, giao thông, người đi bộ, NPC FSM, VFX và các prefab phương tiện. Mã nguồn tự xây dựng gồm 1.494 dòng trong bảy tệp chính, trong đó giao thông và cứu hộ chiếm tỷ trọng lớn nhất. Điều này phù hợp với trọng tâm đề tài là điều phối và mô phỏng hành vi.")
para(doc,"Về tính đúng logic, các lớp thuần sử dụng guard clause và trạng thái rời rạc giúp giới hạn chuyển đổi không hợp lệ. FireResponse không cho Dispatch khi xe không Ready; Arrive không chấp nhận xe chưa EnRoute; trạng thái kết thúc không tiếp tục Advance. BuildingFireSchedule không chọn lại vị trí đang cháy. CityTrafficFlow chỉ cấp một Owner cho Junction và kiểm tra lối ra trước khi cấp quyền.")
para(doc,"Về khả dụng, người dùng nhận được hướng dẫn trực tiếp và có hai cách nhập lệnh. Màu đỏ, xanh phân biệt xe và ô đỗ; thông báo trạng thái dùng tiếng Việt; đồng hồ còn lại và kết quả được hiển thị. Hạn chế là OnGUI phù hợp nguyên mẫu hơn giao diện sản phẩm hoàn chỉnh, chưa có màn hình bắt đầu, tạm dừng, hướng dẫn nhiều bước hoặc hỗ trợ cảm ứng.")
heading(doc,"4.9 Đánh giá mức độ hoàn thành",2)
table(doc,"Bảng 4.4. Đánh giá mức độ hoàn thành",["Mục","Minh chứng","Mức"],[("Scene đô thị","NewMap được bật trong build; có camera, môi trường, NPC và hệ thống khẩn cấp.","Hoàn thành"),("Giao thông","5 tuyến, 4 junction, tín hiệu 24 s, khoảng cách và hộp OBB.","Hoàn thành"),("Kịch bản cứu hộ","6 pha, 2 xe, giới hạn 60 s, dập lửa 7 s.","Hoàn thành"),("Sự cố nhiều tòa","3 site, lịch theo interval, ClearFire.","Hoàn thành"),("Phản hồi trực quan","GUI, marker, VFX lửa, vòi phun.","Hoàn thành"),("Kiểm thử tự động","Chưa có assembly test NUnit riêng trong Assets.","Chưa hoàn chỉnh"),("Đo hiệu năng","Chưa có log Profiler và thiết bị chuẩn hóa.","Chưa thực hiện")],[3.2,9.3,3])
heading(doc,"4.10 Hạn chế và rủi ro kỹ thuật",2)
para(doc,"Xe cứu hộ hiện đi theo đường thẳng giữa start và bay, không tái sử dụng Route hoặc NavMesh. Vì vậy, BoxCast có thể phát hiện chướng ngại nhưng không tìm đường vòng. Mô hình giao thông dùng tọa độ cố định gắn với NewMap, nên việc thay đổi bản đồ đòi hỏi cấu hình lại tuyến và junction. Phương án khắc phục là chuyển dữ liệu tuyến sang ScriptableObject hoặc spline và xây bộ tìm đường theo đồ thị.")
para(doc,"Kịch bản chỉ có một ca chính và hai phương tiện. BuildingFireSystem hỗ trợ ba điểm nhưng chưa liên kết trực tiếp với EmergencyScenarioSystem. Hiệu ứng dập lửa dựa trên thời gian, không mô hình hóa lưu lượng nước hoặc mức cháy. NPC chưa phản ứng với vùng nguy hiểm. Những giới hạn này không làm sai mục tiêu nguyên mẫu nhưng cần được ghi nhận khi đánh giá khả năng ứng dụng.")
para(doc,"Dự án tái sử dụng nhiều asset bên thứ ba, do đó cần quản lý giấy phép và tránh chỉnh sửa trực tiếp thư mục vendor. Một số vật liệu Standard được chuyển sang URP ở runtime; giải pháp dài hạn là tạo vật liệu URP sẵn trong prefab để giảm chi phí khởi tạo. Tên sản phẩm trong PlayerSettings còn là `baitaplab`, cần đổi trước khi phát hành.")
heading(doc,"4.11 Kết luận chương",2)
para(doc,"Chương 4 đã đối chiếu thiết kế với cấu trúc triển khai, mô tả các tham số và nhánh xử lý, đồng thời xây bộ kiểm thử logic. Sản phẩm hoàn thành phần lõi của mô phỏng điều phối cứu hộ; các khoảng trống còn lại tập trung ở kiểm thử tự động, tìm đường động, đo hiệu năng và mức độ sâu của mô hình cháy.")

# CHAPTER 5
heading(doc,"CHƯƠNG 5. KẾT LUẬN VÀ KIẾN NGHỊ",1,True)
heading(doc,"5.1 Kết luận",2)
para(doc,"Khóa luận đã xây dựng được nguyên mẫu trò chơi mô phỏng ứng phó sự cố cháy trong đô thị bằng Unity. Sản phẩm tích hợp scene NewMap, giao thông nhiều tuyến, người đi bộ, sự cố cháy, xe cứu hỏa, xe cứu thương, phát hiện vật cản, giao diện điều phối và hiệu ứng dập lửa. Luồng nghiệp vụ được biểu diễn bằng máy trạng thái nên có kết quả thành công, hết thời gian và không tới được đích rõ ràng.")
para(doc,"Giải pháp đáp ứng mục tiêu nghiên cứu ở mức nguyên mẫu có thể phát triển tiếp. Phần giao thông xử lý khoảng cách, tăng giảm tốc, tín hiệu và quyền nút giao; phần cứu hộ quản lý thời gian, trạng thái xe và phản hồi; phần cháy nhiều tòa kiểm soát lịch và vị trí; phần NPC cung cấp hoạt động nền và mô hình FSM. Kiến trúc phân mô đun giúp giới hạn phụ thuộc giữa scene với logic.")
table(doc,"Bảng 5.1. Đối chiếu mục tiêu và kết quả",["Mục tiêu","Kết quả","Kết luận"],[("M1 - Scene đô thị","NewMap là scene build chính, tích hợp môi trường và hệ thống.","Đạt"),("M2 - Giao thông","Có 5 tuyến, 4 junction, tín hiệu và chống chồng lấn.","Đạt"),("M3 - Điều phối cứu hộ","Có hai xe, input, thời gian và máy trạng thái.","Đạt"),("M4 - Phản hồi","Có GUI, marker, trạng thái, lửa và vòi phun.","Đạt"),("M5 - Đánh giá","Có phân tích nhánh, ca kiểm thử và giới hạn; chưa có test tự động đầy đủ.","Đạt một phần")],[4,8.8,2.6])
heading(doc,"5.2 Đóng góp",2)
para(doc,"Về kỹ thuật, đề tài cung cấp một mô hình giao thông nhẹ dựa trên tuyến khép kín và hộp định hướng; cơ chế Reservation cho nút giao; lớp FireResponse độc lập với hiển thị; lịch cháy không chọn trùng điểm đang hoạt động; và phát hiện vật cản không cấp phát bộ nhớ mới mỗi lần quét. Về sản phẩm, đề tài tạo được một kịch bản có thể dùng làm nền cho bài học về điều phối, thiết kế trạng thái hoặc phát triển game mô phỏng.")
heading(doc,"5.3 Hạn chế",2)
para(doc,"Sản phẩm chưa phải trình mô phỏng nghiệp vụ cứu hỏa. Đường đi xe cứu hộ còn tuyến tính; dữ liệu giao thông gắn với bản đồ; giao diện dùng OnGUI; chưa có lưu tiến độ, chấm điểm nhiều tiêu chí, âm thanh cảnh báo hoàn chỉnh, dữ liệu nạn nhân hoặc mạng nhiều người chơi. Đánh giá hiện tập trung vào cấu trúc và logic; chưa có báo cáo Profiler, khảo sát người dùng hoặc kiểm thử thiết bị đa cấu hình.")
heading(doc,"5.4 Hướng phát triển",2)
for x in ["Xây dựng đồ thị đường hoặc spline dùng chung cho giao thông và xe cứu hộ; bổ sung thuật toán tìm đường lại khi có chướng ngại.","Liên kết BuildingFireSystem với bộ quản lý nhiều sự cố, ưu tiên theo mức độ nguy hiểm và khoảng cách đơn vị ứng cứu.","Thay OnGUI bằng Canvas hoặc UI Toolkit, hỗ trợ cảm ứng, hướng dẫn và khả năng truy cập.","Bổ sung NUnit EditMode cho FireResponse, BuildingFireSchedule và CityTrafficFlow; thêm PlayMode test cho scene.","Đo hiệu năng bằng Unity Profiler trên cấu hình chuẩn; xây mức chất lượng đồ họa cho máy yếu.","Mô hình hóa vùng khói, mức cháy, nạn nhân và phản ứng NPC; tham vấn chuyên gia nếu hướng tới đào tạo nghiệp vụ."]:
    bullet(doc,x)
heading(doc,"5.5 Kiến nghị",2)
para(doc,"Khi tiếp tục đề tài, nên ưu tiên kiểm thử tự động và tách dữ liệu bản đồ trước khi mở rộng đồ họa. Các tài nguyên bên thứ ba cần được kiểm tra giấy phép và ghi nguồn. Nếu dùng trong đào tạo, nội dung nghiệp vụ, chỉ số thời gian và tiêu chí chấm điểm phải được thẩm định bởi đơn vị chuyên môn; nguyên mẫu hiện tại chỉ nên được xem là công cụ minh họa kỹ thuật.")

heading(doc,"TÀI LIỆU THAM KHẢO",1,True)
refs=[
"[1] Unity Technologies, “Upgrade to Unity 2022 LTS,” Unity Manual 2022.3, 2022. [Online]. Available: https://docs.unity3d.com/2022.3/Documentation/Manual/UpgradeGuide2022LTS.html. [Accessed: 27-Nov-2026].",
"[2] Unity Technologies, “Render pipeline feature comparison,” Unity Manual 2022.3, 2022. [Online]. Available: https://docs.unity3d.com/2022.3/Documentation/Manual/render-pipelines-feature-comparison.html. [Accessed: 27-Nov-2026].",
"[3] Unity Technologies, “AI Navigation package 1.1,” Unity Package Documentation, 2023. [Online]. Available: https://docs.unity3d.com/Packages/com.unity.ai.navigation@1.1/manual/index.html. [Accessed: 27-Nov-2026].",
"[4] Unity Technologies, “Physics.BoxCastNonAlloc,” Unity Scripting API. [Online]. Available: https://docs.unity3d.com/ScriptReference/Physics.BoxCastNonAlloc.html. [Accessed: 27-Nov-2026].",
"[5] Unity Technologies, “CharacterController.Move,” Unity Scripting API. [Online]. Available: https://docs.unity3d.com/ScriptReference/CharacterController.Move.html. [Accessed: 27-Nov-2026].",
"[6] Unity Technologies, “Line Renderer component,” Unity Manual 2022.3. [Online]. Available: https://docs.unity3d.com/2022.3/Documentation/Manual/class-LineRenderer.html. [Accessed: 27-Nov-2026].",
"[7] Microsoft, “Classes, structs, and records,” Microsoft Learn, 2025. [Online]. Available: https://learn.microsoft.com/dotnet/csharp/programming-guide/classes-and-structs/. [Accessed: 27-Nov-2026].",
"[8] Microsoft, “C# language documentation,” Microsoft Learn, 2026. [Online]. Available: https://learn.microsoft.com/dotnet/csharp/. [Accessed: 27-Nov-2026].",
"[9] Unity Technologies, “NavMesh Agent,” Unity Manual 2022.3. [Online]. Available: https://docs.unity3d.com/2022.3/Documentation/Manual/class-NavMeshAgent.html. [Accessed: 27-Nov-2026].",
"[10] Unity Technologies, “Time and frame rate management,” Unity Manual 2022.3. [Online]. Available: https://docs.unity3d.com/2022.3/Documentation/Manual/TimeFrameManagement.html. [Accessed: 27-Nov-2026]."
]
for r in refs: para(doc,r,first=False,after=6)

heading(doc,"PHỤ LỤC",1,True)
heading(doc,"Phụ lục A Cấu trúc dự án",2)
for x in ["Assets/Scenes/NewMap.unity - scene chính được đưa vào build.","Assets/Scripts - bảy tệp mã nguồn tự xây dựng.","Assets/ithappy - thành phố và nhân vật tái sử dụng.","Assets/Toon Vehicles Free - prefab xe cứu thương và phương tiện.","Assets/Vefects - hiệu ứng lửa URP.","Packages/manifest.json - danh sách package.","ProjectSettings - cấu hình editor, build, input và đồ họa."]:
    bullet(doc,x)
heading(doc,"Phụ lục B Hướng dẫn vận hành nguyên mẫu",2)
for i,x in enumerate(["Mở dự án bằng Unity 2022.3.62f3.","Mở scene Assets/Scenes/NewMap.unity và nhấn Play.","Chờ thông báo phát hiện cháy sau khoảng 2 giây.","Nhấn phím 1 hoặc nút xe cứu hỏa; nhấn phím 2 hoặc nút xe cứu thương.","Quan sát ô đỗ, trạng thái xe và bộ đếm 60 giây.","Khi cả hai xe đến, quan sát vòi phun trong 7 giây và thông báo hoàn tất.","Nếu xe bị chặn liên tục hoặc hết thời gian, ghi nhận trạng thái lỗi để điều chỉnh scene."] ,1):
    para(doc,f"{i}. {x}",first=False,after=3)
doc.add_page_break()
heading(doc,"Phụ lục C Ma trận truy vết",2)
table(doc,"Ma trận truy vết yêu cầu - mã nguồn",["Yêu cầu","Mô đun","Điểm kiểm tra"],[("FR01","NewMap, CityPedestrianNPC, DemoTrafficSystem","Scene có đối tượng và component."),("FR02","EmergencyScenarioSystem, BuildingFireSystem","VFX được tạo theo trạng thái/lịch."),("FR03","OnGUI, FireResponse.Dispatch","Nút và phím 1/2."),("FR04","HasObstacle, FireResponse.Block","BoxCast và BlockedTime."),("FR05","FireResponse.Arrive/Advance","Hai Arrived mới Suppressing."),("FR06","GetIncidentMessage, GetVehicleMessage","Thông báo và thời gian."),("FR07","BuildingFireSchedule","Ba site và ClearFire.")],[2.2,6,7])
para(doc,"Ma trận truy vết được dùng để kiểm tra mỗi yêu cầu chức năng đều có mô đun triển khai và điểm quan sát cụ thể. Khi bổ sung yêu cầu mới, cần thêm ít nhất một ca kiểm thử tương ứng và cập nhật cả ma trận này lẫn bảng kiểm thử ở Chương 4.")

# Global cleanup and settings
for p in doc.paragraphs:
    for r in p.runs:
        if r.text: set_font(r,name=r.font.name or "Times New Roman",size=(r.font.size.pt if r.font.size else 13),bold=r.bold,italic=r.italic)
settings=doc.settings._element; update=settings.find(qn("w:updateFields"))
if update is None: update=OxmlElement("w:updateFields"); settings.append(update)
update.set(qn("w:val"),"true")
doc.core_properties.title=TOPIC.title(); doc.core_properties.subject="Báo cáo khóa luận tốt nghiệp"; doc.core_properties.author="Sinh viên Khoa Công nghệ Thông tin"
OUT.parent.mkdir(parents=True,exist_ok=True); doc.save(str(OUT)); print(OUT)
