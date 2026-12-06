# Template execution contract

- Reference: `D:\aaaaaaaaaaaaaaaaaaaaaaaaaaa\KLTN_chinh\tmp\report_sources\bieu_mau_khoa_luan.docx`
- SHA-256: `6C2E04C8A2DB34DE2F350C58B22EA0688B4B15EA8D18019AC115FD49A00A7937`
- Sections: 3; page count pending Word render because the bundled runtime has no LibreOffice.
- Source structure: 322 body paragraphs, 3 tables, school logo/media retained from the package.

## Page system

- Portrait Letter in the source (8.50 x 11.00 in); the written instructions require A4, so the final document intentionally changes every section to A4.
- Required margins: left 3.5 cm, right 2 cm, top 2.5 cm, bottom 3 cm.
- The final uses three sections: unnumbered cover pages; Roman-numbered front matter; Arabic-numbered main content.
- Footer page numbers are bottom-right. Headers are omitted.

## Typography

- Body: Times New Roman 13 pt, black, justified, 1.5 line spacing.
- Chapter title: Times New Roman 14 pt, bold, uppercase, centered, page break before.
- Level 1 numbered heading: Times New Roman 13 pt, bold, left aligned, keep with next.
- Level 2 numbered heading: Times New Roman 13 pt, bold italic, left aligned, keep with next.
- Captions: Times New Roman 12 pt, centered; table captions above and figure captions below.
- Cover title roles follow the sample: institution 14 pt bold, report type 18 pt bold, topic 16 pt bold.

## Lists and tables

- Decimal chapter numbering is written into heading text (1.1, 1.1.1, etc.).
- Tables use the available text width, explicit column widths, 0.08 in cell margins, visible black borders, centered header labels, and no fixed row heights.
- Table and figure numbering follows chapter sequence.

## Components and flow

- Order: cover, inner cover, thesis assignment, acknowledgements, supervisor review, contents, abbreviations, list of tables, list of figures, Chapters 1-5, references, appendix.
- School logo from the retained reference is reused on both cover pages.
- Editable slots: student/adviser metadata, topic, thesis assignment, all narrative sections, captions, tables, references and appendix.
- Preserve-only elements: embedded school logo and the institutional names from the sample. Sample instructions and example prose are removed.

## Content slot map

- Student name, ID, class/major, adviser and dates are unknown; the final leaves formal dotted lines in the designated form positions rather than inventing identities.
- Topic is inferred from the implemented product: building an urban fire-emergency response simulation game with Unity.
- Technical claims must be traceable to project scripts, `NewMap.unity`, package manifest or project settings.
- Evaluation results distinguish static code/configuration inspection from executed evidence; failed batch rendering is not presented as a successful test.

## Fidelity gates

- A4 geometry and required margins override the source's Letter geometry.
- The retained reference must remain byte-identical.
- Final render must show readable Vietnamese glyphs, no clipping/overlap, consistent numbering, stable table widths, and correct cover/front/body page transitions.
