function renderInline(text) {
    if (!text) return '';
    const parts = text.split(/(`[^`]+`|\*\*[^*]+\*\*)/g);
    return parts.map((part, idx) => {
        if (part.startsWith('`') && part.endsWith('`') && part.length >= 2) {
            return (
                <code
                    key={idx}
                    className="font-mono text-[11px] bg-slate-100 dark:bg-[#111827] text-indigo-700 dark:text-indigo-400 px-1.5 py-0.5 rounded border border-slate-200 dark:border-[#334155]"
                >
                    {part.slice(1, -1)}
                </code>
            );
        }
        if (part.startsWith('**') && part.endsWith('**') && part.length >= 4) {
            return (
                <strong key={idx} className="font-bold text-slate-900 dark:text-white">
                    {part.slice(2, -2)}
                </strong>
            );
        }
        return part;
    });
}

function renderTableBlock(tableLines, key) {
    if (tableLines.length === 0) return null;

    const headers = tableLines[0]
        .split('|')
        .map((s) => s.trim())
        .filter((_, idx, arr) => idx > 0 && idx < arr.length - 1);

    if (headers.length === 0) return null;

    const hasSeparator = tableLines.length > 1 && tableLines[1].includes('-');
    const rowStartIndex = hasSeparator ? 2 : 1;

    const rows = tableLines
        .slice(rowStartIndex)
        .map((line) =>
            line
                .split('|')
                .map((s) => s.trim())
                .filter((_, idx, arr) => idx > 0 && idx < arr.length - 1)
        )
        .filter((row) => row.length > 0);

    return (
        <div
            key={key}
            className="my-2.5 w-full max-w-full overflow-x-auto min-w-0 rounded-xl border border-slate-200 dark:border-[#334155] shadow-2xs bg-white dark:bg-[#1E293B]"
        >
            <table className="w-full text-left text-xs min-w-full divide-y divide-slate-200 dark:divide-[#334155]">
                <thead className="bg-slate-50 dark:bg-[#111827] text-[11px] font-bold text-slate-700 dark:text-[#CBD5E1] uppercase tracking-wider">
                    <tr>
                        {headers.map((h, idx) => (
                            <th key={idx} className="px-3 py-2 whitespace-nowrap font-semibold">
                                {renderInline(h)}
                            </th>
                        ))}
                    </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-[#334155]/60 bg-white dark:bg-[#1E293B]">
                    {rows.map((row, rIdx) => (
                        <tr key={rIdx} className="hover:bg-slate-50/60 dark:hover:bg-[#273449]/50 transition">
                            {row.map((cell, cIdx) => (
                                <td
                                    key={cIdx}
                                    className="px-3 py-2 text-slate-700 dark:text-[#F1F5F9] whitespace-nowrap text-[11px]"
                                >
                                    {renderInline(cell)}
                                </td>
                            ))}
                        </tr>
                    ))}
                </tbody>
            </table>
        </div>
    );
}

export default function AssistantMessageContent({ content, isCurrentStreaming = false }) {
    if (!content) {
        return isCurrentStreaming ? (
            <span className="inline-block w-2 h-4 bg-indigo-500 animate-pulse align-middle" />
        ) : null;
    }

    const lines = content.split('\n');
    const elements = [];
    let i = 0;

    while (i < lines.length) {
        const line = lines[i];
        const trimmed = line.trim();

        if (trimmed.startsWith('```')) {
            const codeLines = [];
            i++;
            while (i < lines.length && !lines[i].trim().startsWith('```')) {
                codeLines.push(lines[i]);
                i++;
            }
            if (i < lines.length && lines[i].trim().startsWith('```')) {
                i++;
            }
            elements.push(
                <pre
                    key={`code-${i}`}
                    className="my-2 overflow-x-auto rounded-xl border border-slate-200 dark:border-[#334155] bg-slate-900 text-slate-100 p-3 font-mono text-[11px] leading-relaxed"
                >
                    <code>{codeLines.join('\n')}</code>
                </pre>
            );
            continue;
        }

        if (trimmed.startsWith('|') && (trimmed.endsWith('|') || (isCurrentStreaming && i === lines.length - 1)) && trimmed.length > 2) {
            const tableLines = [trimmed];
            i++;
            while (i < lines.length) {
                const nextTrimmed = lines[i].trim();
                if (nextTrimmed.startsWith('|') && (nextTrimmed.endsWith('|') || (isCurrentStreaming && i === lines.length - 1))) {
                    tableLines.push(nextTrimmed);
                    i++;
                } else {
                    break;
                }
            }
            elements.push(renderTableBlock(tableLines, `tbl-${i}`));
            continue;
        }

        if (trimmed.startsWith('### ')) {
            elements.push(
                <h3
                    key={`h3-${i}`}
                    className="text-xs font-bold text-slate-900 dark:text-white mt-3 mb-1 first:mt-0 tracking-wide uppercase"
                >
                    {renderInline(trimmed.substring(4))}
                </h3>
            );
            i++;
            continue;
        }
        if (trimmed.startsWith('## ')) {
            elements.push(
                <h2
                    key={`h2-${i}`}
                    className="text-sm font-bold text-slate-900 dark:text-white mt-3.5 mb-1.5 first:mt-0"
                >
                    {renderInline(trimmed.substring(3))}
                </h2>
            );
            i++;
            continue;
        }
        if (trimmed.startsWith('# ')) {
            elements.push(
                <h1
                    key={`h1-${i}`}
                    className="text-base font-extrabold text-slate-900 dark:text-white mt-4 mb-2 first:mt-0"
                >
                    {renderInline(trimmed.substring(2))}
                </h1>
            );
            i++;
            continue;
        }

        if (trimmed.startsWith('- ') || trimmed.startsWith('* ')) {
            const listItems = [trimmed.substring(2)];
            i++;
            while (i < lines.length) {
                const nextTrimmed = lines[i].trim();
                if (nextTrimmed.startsWith('- ') || nextTrimmed.startsWith('* ')) {
                    listItems.push(nextTrimmed.substring(2));
                    i++;
                } else {
                    break;
                }
            }
            elements.push(
                <ul
                    key={`ul-${i}`}
                    className="my-1.5 space-y-1 list-disc list-outside pl-4 text-slate-700 dark:text-[#E2E8F0]"
                >
                    {listItems.map((item, idx) => (
                        <li key={idx} className="leading-relaxed">
                            {renderInline(item)}
                        </li>
                    ))}
                </ul>
            );
            continue;
        }

        if (/^\d+\.\s+/.test(trimmed)) {
            const listItems = [trimmed.replace(/^\d+\.\s+/, '')];
            i++;
            while (i < lines.length) {
                const nextTrimmed = lines[i].trim();
                if (/^\d+\.\s+/.test(nextTrimmed)) {
                    listItems.push(nextTrimmed.replace(/^\d+\.\s+/, ''));
                    i++;
                } else {
                    break;
                }
            }
            elements.push(
                <ol
                    key={`ol-${i}`}
                    className="my-1.5 space-y-1 list-decimal list-outside pl-4 text-slate-700 dark:text-[#E2E8F0]"
                >
                    {listItems.map((item, idx) => (
                        <li key={idx} className="leading-relaxed">
                            {renderInline(item)}
                        </li>
                    ))}
                </ol>
            );
            continue;
        }

        if (trimmed.startsWith('> ')) {
            elements.push(
                <blockquote
                    key={`bq-${i}`}
                    className="border-l-3 border-indigo-500 pl-3 my-2 text-slate-600 dark:text-[#CBD5E1] italic"
                >
                    {renderInline(trimmed.substring(2))}
                </blockquote>
            );
            i++;
            continue;
        }

        if (trimmed.length > 0) {
            elements.push(
                <p key={`p-${i}`} className="my-1 leading-relaxed text-slate-800 dark:text-[#F1F5F9] break-words">
                    {renderInline(trimmed)}
                </p>
            );
        }

        i++;
    }

    return <>{elements}</>;
}
