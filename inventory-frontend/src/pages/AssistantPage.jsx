import { useAuth } from '../context/AuthContext';
import { useAssistant } from '../context/AssistantContext';
import { useEffect, useRef } from 'react';
import {
    Sparkles,
    Send,
    Bot,
    User,
    RotateCcw,
    Shield,
    ArrowRight,
    Square
} from 'lucide-react';
import AssistantMessageContent from '../components/assistant/AssistantMessageContent';
import PurchaseOrderProposalCard from '../components/assistant/PurchaseOrderProposalCard';
import SalesOrderProposalCard from '../components/assistant/SalesOrderProposalCard';

export const AssistantPage = () => {
    const { permissions } = useAuth();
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

    const messagesEndRef = useRef(null);
    const inputRef = useRef(null);

    useEffect(() => {
        messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
    }, [messages, loading, isStreaming, streamingStatus]);

    const handleSend = (textToSend) => {
        void sendMessage(textToSend, () => {
            setTimeout(() => inputRef.current?.focus(), 100);
        });
    };

    const handleStopGenerating = () => {
        stopGenerating();
    };

    const handleClearChat = () => {
        clearChat(() => {
            setTimeout(() => inputRef.current?.focus(), 100);
        });
    };

    return (
        <div className="flex flex-col h-[calc(100dvh-5.25rem)] sm:h-[calc(100dvh-8.5rem)] min-h-[420px] w-full max-w-5xl mx-auto min-w-0">
            {/* Header Banner — single compact row on mobile */}
            <div className="flex items-center justify-between gap-2 pb-2.5 sm:pb-3 border-b border-slate-200 dark:border-[#334155] shrink-0">
                <div className="flex items-center gap-2.5 sm:gap-3 min-w-0">
                    <div className="flex h-9 w-9 sm:h-10 sm:w-10 items-center justify-center rounded-xl sm:rounded-2xl bg-indigo-600 dark:bg-indigo-500 text-white shadow-xs shrink-0">
                        <Sparkles className="h-4 w-4 sm:h-5 sm:w-5" aria-hidden="true" />
                    </div>
                    <div className="min-w-0">
                        <h1 className="text-base sm:text-lg font-extrabold text-slate-900 dark:text-[#F1F5F9] truncate">
                            Inventory Assistant
                        </h1>
                        <p className="text-[11px] text-slate-500 dark:text-[#94A3B8] truncate">
                            Ask about stock, replenishment, forecasts, or draft proposals
                        </p>
                    </div>
                </div>

                <button
                    type="button"
                    onClick={handleClearChat}
                    disabled={messages.length === 0 && !isStreaming}
                    className="inline-flex min-h-[44px] sm:min-h-[36px] items-center gap-1.5 rounded-xl border border-slate-200 dark:border-[#334155] bg-white dark:bg-[#1E293B] px-3 py-1.5 text-xs font-semibold text-slate-700 dark:text-[#F1F5F9] hover:bg-slate-50 dark:hover:bg-[#273449] transition disabled:opacity-50 cursor-pointer shadow-2xs shrink-0 touch-manipulation active:scale-[0.97]"
                    title="Reset conversation session"
                >
                    <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
                    <span>New Chat</span>
                </button>
            </div>

            {/* Chat Body Container */}
            <div className="flex-1 min-h-0 overflow-y-auto overscroll-contain py-3 space-y-3 sm:pr-1 min-w-0">
                {messages.length === 0 ? (
                    /* Empty State with Suggested Queries */
                    <div className="flex flex-col items-center justify-center min-h-full text-center px-2 py-4 sm:p-6 space-y-5 sm:space-y-6">
                        <div className="flex h-11 w-11 sm:h-14 sm:w-14 items-center justify-center rounded-2xl sm:rounded-3xl bg-indigo-50 dark:bg-[#1E293B] border border-indigo-100 dark:border-[#334155] text-indigo-600 dark:text-indigo-400 shadow-sm">
                            <Bot className="h-6 w-6 sm:h-7 sm:w-7" aria-hidden="true" />
                        </div>
                        <div className="max-w-md space-y-1">
                            <h2 className="text-sm sm:text-base font-bold text-slate-900 dark:text-[#F1F5F9]">
                                How can I assist with your warehouse today?
                            </h2>
                            <p className="text-xs text-slate-500 dark:text-[#94A3B8] leading-relaxed">
                                Ask about real stock levels, low-stock reorder alerts, purchase &amp; sales orders, or audit ledger movements.
                            </p>
                        </div>

                        {suggestedPrompts.length > 0 && (
                            <div className="w-full max-w-2xl space-y-2">
                                <span className="text-[10px] font-bold uppercase tracking-wider text-slate-400 dark:text-[#94A3B8] block text-center">
                                    Suggested Questions
                                </span>
                                <div className="grid grid-cols-1 sm:grid-cols-2 gap-2 text-left">
                                    {suggestedPrompts.map((prompt, idx) => (
                                        <button
                                            key={idx}
                                            type="button"
                                            onClick={() => handleSend(prompt)}
                                            className="min-h-[48px] p-3 rounded-2xl border border-slate-200 dark:border-[#334155] bg-white dark:bg-[#1E293B] hover:border-indigo-400 dark:hover:border-indigo-500 hover:bg-indigo-50/30 dark:hover:bg-[#273449] transition text-xs font-medium text-slate-800 dark:text-[#F1F5F9] flex items-center justify-between gap-2 shadow-2xs group cursor-pointer touch-manipulation active:scale-[0.98]"
                                        >
                                            <span className="line-clamp-2">{prompt}</span>
                                            <ArrowRight className="h-3.5 w-3.5 text-slate-400 dark:text-[#94A3B8] group-hover:text-indigo-600 dark:group-hover:text-indigo-400 shrink-0 transition" aria-hidden="true" />
                                        </button>
                                    ))}
                                </div>
                            </div>
                        )}
                    </div>
                ) : (
                    /* Active Chat Stream */
                    messages.map((msg) => {
                        const isUser = msg.role === 'user';
                        const isCurrentlyStreaming = msg.isStreaming && isStreaming;

                        return (
                            <div
                                key={msg.id}
                                className={`flex gap-2 sm:gap-3 ${isUser ? 'justify-end' : 'justify-start'} min-w-0`}
                            >
                                {!isUser && (
                                    <div className="hidden sm:flex h-8 w-8 items-center justify-center rounded-xl bg-indigo-600 text-white shrink-0 mt-0.5 shadow-xs">
                                        <Bot className="h-4 w-4" aria-hidden="true" />
                                    </div>
                                )}

                                <div className={`flex flex-col ${isUser ? 'max-w-[88%] sm:max-w-[82%] items-end' : 'w-full sm:w-auto sm:max-w-[85%] items-start'} min-w-0`}>
                                    <div
                                        className={`p-3 sm:p-3.5 rounded-2xl text-xs min-w-0 max-w-full break-words shadow-2xs ${
                                            isUser
                                                ? 'bg-blue-600 text-white rounded-tr-none'
                                                : msg.isError
                                                ? 'border border-rose-300 dark:border-rose-900/60 bg-rose-50 dark:bg-rose-950/40 text-rose-800 dark:text-rose-200 rounded-tl-none'
                                                : 'border border-slate-200 dark:border-[#334155] bg-white dark:bg-[#1E293B] text-slate-800 dark:text-[#F1F5F9] rounded-tl-none'
                                        }`}
                                    >
                                        <div className="space-y-1 min-w-0 max-w-full">
                                            {isUser ? (
                                                <p className="whitespace-pre-wrap leading-relaxed">{msg.content}</p>
                                            ) : (
                                                <>
                                                    <AssistantMessageContent
                                                        content={msg.content}
                                                        isCurrentStreaming={isCurrentlyStreaming}
                                                    />
                                                    {isCurrentlyStreaming && (
                                                        <span className="inline-block w-1.5 h-3.5 ml-1 bg-indigo-500 animate-pulse align-middle" />
                                                    )}
                                                </>
                                            )}
                                        </div>
                                    </div>

                                    {msg.proposals?.filter((proposal) => permissions.canWarehouse(proposal.warehouseId, 'Supervisor')).map((proposal) => (
                                        <PurchaseOrderProposalCard
                                            key={proposal.id}
                                            initialProposal={proposal}
                                            initialReceipt={msg.proposalReceipts?.[proposal.id] ?? null}
                                            initialCancelled={Boolean(msg.cancelledProposals?.[proposal.id])}
                                            onDraftCreated={(draft) => recordDraftReceipt(msg.id, proposal.id, draft)}
                                            onProposalUpdated={(updated) => updateProposal(msg.id, updated)}
                                            onProposalCancelled={(proposalId) => markProposalCancelled(msg.id, proposalId)}
                                        />
                                    ))}
                                    {msg.salesOrderProposals?.filter((proposal) => permissions.canWarehouse(proposal.warehouseId, 'Supervisor')).map((proposal) => (
                                        <SalesOrderProposalCard
                                            key={proposal.id}
                                            initialProposal={proposal}
                                            initialReceipt={msg.salesProposalReceipts?.[proposal.id] ?? null}
                                            initialCancelled={Boolean(msg.cancelledSalesProposals?.[proposal.id])}
                                            onDraftCreated={(draft) => recordSalesDraftReceipt(msg.id, proposal.id, draft)}
                                            onProposalUpdated={(updated) => updateSalesProposal(msg.id, updated)}
                                            onProposalCancelled={(proposalId) => markSalesProposalCancelled(msg.id, proposalId)}
                                        />
                                    ))}
                                    <span className="text-[10px] text-slate-400 dark:text-[#94A3B8] mt-1 px-1">
                                        {msg.timestamp}
                                    </span>
                                </div>

                                {isUser && (
                                    <div className="hidden sm:flex h-8 w-8 items-center justify-center rounded-xl bg-slate-200 dark:bg-[#273449] text-slate-700 dark:text-[#CBD5E1] shrink-0 mt-0.5">
                                        <User className="h-4 w-4" aria-hidden="true" />
                                    </div>
                                )}
                            </div>
                        );
                    })
                )}

                {/* Thinking / Streaming Status Indicator */}
                {isStreaming && streamingStatus && (
                    <div className="flex gap-2 sm:gap-3 justify-start min-w-0">
                        <div className="hidden sm:flex h-8 w-8 items-center justify-center rounded-xl bg-indigo-600 text-white shrink-0 shadow-xs">
                            <Bot className="h-4 w-4" aria-hidden="true" />
                        </div>
                        <div className="p-3 rounded-2xl rounded-tl-none border border-slate-200 dark:border-[#334155] bg-white dark:bg-[#1E293B] shadow-xs flex items-center gap-2.5">
                            <div className="flex gap-1">
                                <span className="h-1.5 w-1.5 rounded-full bg-indigo-600 animate-bounce" style={{ animationDelay: '0ms' }} />
                                <span className="h-1.5 w-1.5 rounded-full bg-indigo-600 animate-bounce" style={{ animationDelay: '150ms' }} />
                                <span className="h-1.5 w-1.5 rounded-full bg-indigo-600 animate-bounce" style={{ animationDelay: '300ms' }} />
                            </div>
                            <span className="text-xs font-semibold text-slate-600 dark:text-[#CBD5E1]">
                                {streamingStatus}
                            </span>
                        </div>
                    </div>
                )}

                <div ref={messagesEndRef} />
            </div>

            {/* Bottom Controls & Input Area */}
            <div className="pt-2 pb-[env(safe-area-inset-bottom)] border-t border-slate-200 dark:border-[#334155] shrink-0 space-y-2 min-w-0">
                {/* Stop Generating Button */}
                {isStreaming && (
                    <div className="flex justify-center -mt-1 mb-1">
                        <button
                            type="button"
                            onClick={handleStopGenerating}
                            className="inline-flex min-h-[40px] items-center gap-1.5 rounded-full border border-slate-300 dark:border-[#475569] bg-white dark:bg-[#1E293B] px-4 py-1.5 text-xs font-semibold text-slate-700 dark:text-[#F1F5F9] shadow-sm hover:bg-slate-50 dark:hover:bg-[#273449] cursor-pointer transition touch-manipulation active:scale-[0.97]"
                        >
                            <Square className="h-3 w-3 fill-rose-500 text-rose-500" aria-hidden="true" />
                            <span>Stop Generating</span>
                        </button>
                    </div>
                )}

                <form
                    onSubmit={(e) => {
                        e.preventDefault();
                        handleSend();
                    }}
                    className="relative flex items-center"
                >
                    <input
                        ref={inputRef}
                        type="text"
                        placeholder="Ask about inventory, reorder points, or orders..."
                        value={input}
                        onChange={(e) => setInput(e.target.value)}
                        disabled={loading || isStreaming}
                        className="w-full min-h-[48px] rounded-2xl border border-slate-300 dark:border-[#334155] bg-white dark:bg-[#1E293B] pl-4 pr-14 py-2.5 text-base sm:text-xs text-slate-900 dark:text-[#F1F5F9] placeholder-slate-400 dark:placeholder-slate-500 outline-none focus:border-indigo-500 dark:focus:border-indigo-400 focus:ring-2 focus:ring-indigo-500/20 shadow-xs transition disabled:opacity-60"
                    />
                    <button
                        type="submit"
                        aria-label="Send message"
                        disabled={!input.trim() || loading || isStreaming}
                        className="absolute right-1.5 h-10 w-10 sm:h-9 sm:w-9 flex items-center justify-center rounded-xl bg-indigo-600 hover:bg-indigo-500 text-white transition disabled:opacity-40 disabled:hover:bg-indigo-600 cursor-pointer shadow-xs touch-manipulation active:scale-[0.96]"
                    >
                        <Send className="h-4 w-4" aria-hidden="true" />
                    </button>
                </form>

                <div className="flex items-center justify-between text-[11px] text-slate-400 dark:text-[#94A3B8] px-1">
                    <span className="flex items-center gap-1 truncate">
                        <Shield className="h-3 w-3 text-emerald-500 shrink-0" aria-hidden="true" /> Strictly read-only analysis. Proposals require approval.
                    </span>
                    <span className="hidden sm:inline font-mono shrink-0">
                        Press Enter to send
                    </span>
                </div>
            </div>
        </div>
    );
};

export default AssistantPage;
