import { useEffect, useRef, useState } from 'react';
import { Bot, Loader2, Maximize2, MessageSquare, RotateCcw, Send, Sparkles, Square, User, X } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';
import { useAssistant } from '../../context/AssistantContext';
import PurchaseOrderProposalCard from './PurchaseOrderProposalCard';
import SalesOrderProposalCard from './SalesOrderProposalCard';
import AssistantMessageContent from './AssistantMessageContent';

export default function AssistantDrawer() {
    const [open, setOpen] = useState(false);
    const { permissions } = useAuth();
    const navigate = useNavigate();
    const {
        messages,
        input,
        setInput,
        loading,
        isStreaming,
        streamingStatus,
        suggestedPrompts,
        sendMessage,
        stopGenerating,
        clearChat,
        updateProposal,
        recordDraftReceipt,
        markProposalCancelled,
        updateSalesProposal,
        recordSalesDraftReceipt,
        markSalesProposalCancelled
    } = useAssistant();

    const endRef = useRef(null);
    const inputRef = useRef(null);

    useEffect(() => {
        if (open) {
            endRef.current?.scrollIntoView({ behavior: 'smooth' });
        }
    }, [open, messages, loading, isStreaming]);

    useEffect(() => {
        if (open) {
            const t = setTimeout(() => inputRef.current?.focus(), 80);
            return () => clearTimeout(t);
        }
    }, [open]);

    const handleSubmit = (e) => {
        e.preventDefault();
        if (!input.trim() || loading || isStreaming) return;
        void sendMessage(input, () => setTimeout(() => inputRef.current?.focus(), 80));
    };

    if (!open) {
        return (
            <button
                type="button"
                onClick={() => setOpen(true)}
                aria-label="Open Inventory Assistant"
                className="fixed bottom-4 right-4 sm:bottom-5 sm:right-5 z-40 inline-flex min-h-[44px] items-center gap-2 rounded-full bg-indigo-600 px-4 py-2.5 sm:py-3 text-xs font-bold text-white shadow-lg shadow-indigo-600/30 transition hover:bg-indigo-700 active:scale-[0.97] cursor-pointer touch-manipulation"
            >
                <Sparkles className="h-4 w-4" />
                <span>Assistant</span>
            </button>
        );
    }

    return (
        <aside
            aria-label="Inventory Assistant"
            className="fixed inset-x-3 bottom-3 sm:inset-x-auto sm:bottom-4 sm:right-4 z-40 flex h-[min(600px,82dvh)] sm:w-[440px] flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-slate-700 dark:bg-slate-900"
        >
            {/* Header */}
            <div className="flex items-center justify-between gap-2 border-b border-slate-200 bg-slate-50 px-3.5 sm:px-4 py-2.5 sm:py-3 dark:border-slate-800 dark:bg-slate-950">
                <div className="flex items-center gap-2.5 min-w-0">
                    <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-xl bg-indigo-600 text-white">
                        <Bot className="h-4 w-4" />
                    </div>
                    <div className="min-w-0">
                        <h2 className="text-sm font-bold text-slate-900 dark:text-white truncate">Inventory Assistant</h2>
                        <p className="text-[11px] text-slate-500 dark:text-slate-400 truncate">
                            Ask about stock, orders, or create draft proposals
                        </p>
                    </div>
                </div>
                <div className="flex items-center gap-1 shrink-0">
                    {messages.length > 0 && (
                        <button
                            type="button"
                            onClick={() => clearChat()}
                            title="New conversation"
                            aria-label="New conversation"
                            className="inline-flex h-10 w-10 sm:h-8 sm:w-8 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-200/60 hover:text-slate-700 dark:hover:bg-slate-800 dark:hover:text-slate-200 touch-manipulation"
                        >
                            <RotateCcw className="h-4 w-4 sm:h-3.5 sm:w-3.5" />
                        </button>
                    )}
                    <button
                        type="button"
                        onClick={() => { setOpen(false); navigate('/assistant'); }}
                        title="Open full view"
                        aria-label="Open full view"
                        className="inline-flex h-10 w-10 sm:h-8 sm:w-8 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-200/60 hover:text-slate-700 dark:hover:bg-slate-800 dark:hover:text-slate-200 touch-manipulation"
                    >
                        <Maximize2 className="h-4 w-4 sm:h-3.5 sm:w-3.5" />
                    </button>
                    <button
                        type="button"
                        onClick={() => setOpen(false)}
                        aria-label="Close Assistant"
                        className="inline-flex h-10 w-10 sm:h-8 sm:w-8 items-center justify-center rounded-lg text-slate-400 hover:bg-slate-200/60 hover:text-slate-700 dark:hover:bg-slate-800 dark:hover:text-slate-200 touch-manipulation"
                    >
                        <X className="h-4 w-4" />
                    </button>
                </div>
            </div>

            {/* Messages */}
            <div className="flex-1 space-y-3 overflow-y-auto overscroll-contain p-3.5 sm:p-4 text-xs min-w-0">
                {messages.length === 0 ? (
                    <div className="flex h-full flex-col justify-center space-y-3 text-center">
                        <div className="mx-auto flex h-10 w-10 items-center justify-center rounded-xl bg-indigo-50 text-indigo-600 dark:bg-indigo-950/60 dark:text-indigo-400">
                            <MessageSquare className="h-5 w-5" />
                        </div>
                        <div>
                            <p className="text-sm font-semibold text-slate-900 dark:text-white">How can I help?</p>
                            <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
                                Check warehouse stock, review replenishment needs, or prepare draft purchase and sales order proposals.
                            </p>
                        </div>
                        {suggestedPrompts.length > 0 && (
                            <div className="space-y-1.5 pt-2 text-left">
                                {suggestedPrompts.slice(0, 3).map((prompt) => (
                                    <button
                                        key={prompt}
                                        type="button"
                                        onClick={() => void sendMessage(prompt)}
                                        className="block w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2 text-left text-xs text-slate-700 transition hover:border-indigo-300 hover:bg-indigo-50/60 dark:border-slate-800 dark:bg-slate-800/60 dark:text-slate-200 dark:hover:border-indigo-700"
                                    >
                                        {prompt}
                                    </button>
                                ))}
                            </div>
                        )}
                    </div>
                ) : (
                    messages.map((msg) => {
                        const isUser = msg.role === 'user';
                        return (
                            <div key={msg.id} className={`flex gap-2 ${isUser ? 'justify-end' : 'justify-start'}`}>
                                {!isUser && (
                                    <div className="mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-lg bg-indigo-600 text-white">
                                        <Bot className="h-3.5 w-3.5" />
                                    </div>
                                )}
                                <div className={`min-w-0 max-w-[90%] sm:max-w-[85%] space-y-2 ${isUser ? 'items-end' : 'items-start'}`}>
                                    <div
                                        className={`rounded-2xl px-3.5 py-2.5 leading-relaxed min-w-0 max-w-full ${
                                            isUser
                                                ? 'bg-indigo-600 text-white whitespace-pre-wrap'
                                                : msg.isError
                                                    ? 'border border-red-200 bg-red-50 text-red-800 dark:border-red-900/50 dark:bg-red-950/40 dark:text-red-200'
                                                    : 'border border-slate-200 bg-slate-50 text-slate-800 dark:border-slate-800 dark:bg-slate-800/70 dark:text-slate-100'
                                        }`}
                                    >
                                        {isUser ? (
                                            msg.content
                                        ) : (
                                            <AssistantMessageContent
                                                content={msg.content}
                                                isCurrentStreaming={Boolean(msg.isStreaming)}
                                            />
                                        )}
                                    </div>

                                    {msg.proposals?.filter(p => permissions.canWarehouse(p.warehouseId, 'Supervisor')).map(p => (
                                        <PurchaseOrderProposalCard
                                            key={p.id}
                                            initialProposal={p}
                                            initialReceipt={msg.proposalReceipts?.[p.id] ?? null}
                                            initialCancelled={Boolean(msg.cancelledProposals?.[p.id])}
                                            onDraftCreated={draft => recordDraftReceipt(msg.id, p.id, draft)}
                                            onProposalUpdated={updated => updateProposal(msg.id, updated)}
                                            onProposalCancelled={pid => markProposalCancelled(msg.id, pid)}
                                        />
                                    ))}
                                    {msg.salesOrderProposals?.filter(p => permissions.canWarehouse(p.warehouseId, 'Supervisor')).map(p => (
                                        <SalesOrderProposalCard
                                            key={p.id}
                                            initialProposal={p}
                                            initialReceipt={msg.salesProposalReceipts?.[p.id] ?? null}
                                            initialCancelled={Boolean(msg.cancelledSalesProposals?.[p.id])}
                                            onDraftCreated={draft => recordSalesDraftReceipt(msg.id, p.id, draft)}
                                            onProposalUpdated={updated => updateSalesProposal(msg.id, updated)}
                                            onProposalCancelled={pid => markSalesProposalCancelled(msg.id, pid)}
                                        />
                                    ))}
                                </div>
                                {isUser && (
                                    <div className="mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-lg bg-slate-200 text-slate-700 dark:bg-slate-700 dark:text-slate-200">
                                        <User className="h-3.5 w-3.5" />
                                    </div>
                                )}
                            </div>
                        );
                    })
                )}
                {(loading || isStreaming) && (
                    <div className="flex items-center gap-2 text-xs text-slate-500 dark:text-slate-400">
                        <Loader2 className="h-3.5 w-3.5 animate-spin text-indigo-600" />
                        <span>{streamingStatus || 'Preparing response...'}</span>
                    </div>
                )}
                <div ref={endRef} />
            </div>

            {/* Composer */}
            <form onSubmit={handleSubmit} className="border-t border-slate-200 bg-white p-3 pb-[calc(0.75rem+env(safe-area-inset-bottom))] sm:pb-3 dark:border-slate-800 dark:bg-slate-950">
                <div className="flex items-center gap-2">
                    <input
                        ref={inputRef}
                        type="text"
                        value={input}
                        onChange={(e) => setInput(e.target.value)}
                        placeholder="Ask about stock, orders, or forecasts..."
                        className="flex-1 min-h-[44px] sm:min-h-[38px] rounded-xl border border-slate-300 bg-slate-50 px-3 py-2 text-base sm:text-xs text-slate-900 placeholder:text-slate-400 focus:border-indigo-500 focus:bg-white focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-white"
                    />
                    {isStreaming ? (
                        <button
                            type="button"
                            onClick={stopGenerating}
                            aria-label="Stop generating"
                            className="inline-flex h-11 w-11 sm:h-9 sm:w-9 shrink-0 items-center justify-center rounded-xl bg-rose-600 text-white hover:bg-rose-700 touch-manipulation"
                        >
                            <Square className="h-4 w-4 sm:h-3.5 sm:w-3.5 fill-current" />
                        </button>
                    ) : (
                        <button
                            type="submit"
                            disabled={!input.trim() || loading}
                            aria-label="Send message"
                            className="inline-flex h-11 w-11 sm:h-9 sm:w-9 shrink-0 items-center justify-center rounded-xl bg-indigo-600 text-white hover:bg-indigo-700 disabled:opacity-50 touch-manipulation"
                        >
                            <Send className="h-4 w-4 sm:h-3.5 sm:w-3.5" />
                        </button>
                    )}
                </div>
            </form>
        </aside>
    );
}
