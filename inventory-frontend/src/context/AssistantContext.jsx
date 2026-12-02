import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react';
import { useAuth } from './AuthContext';
import assistantService from '../services/assistantService';

const AssistantContext = createContext(null);

export const AssistantProvider = ({ children }) => {
    const { token, user } = useAuth();
    const [messages, setMessages] = useState([]);
    const [input, setInput] = useState('');
    const [loading, setLoading] = useState(false);
    const [isStreaming, setIsStreaming] = useState(false);
    const [streamingStatus, setStreamingStatus] = useState('');
    const [suggestedPrompts, setSuggestedPrompts] = useState([]);
    const [error, setError] = useState(null);

    const abortControllerRef = useRef(null);
    const nextIdRef = useRef(1);
    const loadedTokenRef = useRef(null);

    useEffect(() => {
        if (!token) {
            if (abortControllerRef.current) {
                abortControllerRef.current.abort();
                abortControllerRef.current = null;
            }
            setMessages([]);
            setInput('');
            setSuggestedPrompts([]);
            setError(null);
            setLoading(false);
            setIsStreaming(false);
            setStreamingStatus('');
            loadedTokenRef.current = null;
            return;
        }

        if (loadedTokenRef.current === token) {
            return;
        }

        if (loadedTokenRef.current && loadedTokenRef.current !== token) {
            setMessages([]);
            setInput('');
            setError(null);
        }
        loadedTokenRef.current = token;

        let active = true;
        assistantService.getSuggestedPrompts()
            .then(prompts => {
                if (active) setSuggestedPrompts(prompts || []);
            })
            .catch(err => {
                console.error('Failed to load suggested prompts:', err);
            });

        return () => {
            active = false;
        };
    }, [token, user?.id]);

    const sendMessage = useCallback(async (textToSend, onComplete) => {
        const prompt = (textToSend ?? input).trim();
        if (!prompt || loading || isStreaming) return;

        setError(null);
        setInput('');

        const userMsgId = nextIdRef.current++;
        const assistantMsgId = nextIdRef.current++;
        const timestamp = new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });

        const userMsg = {
            id: userMsgId,
            role: 'user',
            content: prompt,
            timestamp
        };

        const assistantPlaceholder = {
            id: assistantMsgId,
            role: 'assistant',
            content: '',
            toolsUsed: [],
            isStreaming: true,
            timestamp
        };

        const historySnapshot = messages
            .filter(m => (m.content || m.draftReceipts?.length || m.salesDraftReceipts?.length) && !m.isError)
            .map(m => ({
                role: m.role,
                content: [
                    m.content,
                    ...(m.draftReceipts || []).map(draft =>
                        'Draft purchase order created: ' + draft.purchaseOrderNumber + ' (' + draft.id + ').'),
                    ...(m.salesDraftReceipts || []).map(draft =>
                        'Draft sales order created: ' + draft.salesOrderNumber + ' (' + draft.id + ').')
                ].filter(Boolean).join('\n')
            }));

        setMessages(prev => [...prev, userMsg, assistantPlaceholder]);
        setLoading(true);
        setIsStreaming(true);
        setStreamingStatus('Analyzing inquiry...');

        const abortController = new AbortController();
        abortControllerRef.current = abortController;
        let timedOut = false;
        const timeoutId = setTimeout(() => {
            timedOut = true;
            abortController.abort();
        }, 90000);

        try {
            await assistantService.streamChatMessage(
                prompt,
                historySnapshot,
                null,
                (evt) => {
                    if (evt.event === 'thinking') {
                        setStreamingStatus('Thinking...');
                    } else if (evt.event === 'tool_start') {
                        setStreamingStatus('Checking inventory and order records...');
                        setMessages((prev) =>
                            prev.map((m) => {
                                if (m.id !== assistantMsgId) return m;
                                const tools = m.toolsUsed || [];
                                return {
                                    ...m,
                                    toolsUsed: tools.includes(evt.tool) ? tools : [...tools, evt.tool]
                                };
                            })
                        );
                    } else if (evt.event === 'tool_complete') {
                        setStreamingStatus('Preparing response...');
                    } else if (evt.event === 'purchase_order_proposal') {
                        setMessages(prev => prev.map(message => message.id === assistantMsgId
                            ? { ...message, content: evt.message || message.content, proposals: [...(message.proposals || []), ...evt.proposals] }
                            : message));
                    } else if (evt.event === 'sales_order_proposal') {
                        setMessages(prev => prev.map(message => message.id === assistantMsgId
                            ? {
                                ...message,
                                content: evt.message || message.content,
                                salesOrderProposals: [...(message.salesOrderProposals || []), ...(evt.salesOrderProposals || [])]
                            }
                            : message));
                    } else if (evt.event === 'token') {
                        setStreamingStatus('');
                        setMessages((prev) =>
                            prev.map((m) =>
                                m.id === assistantMsgId
                                    ? { ...m, content: (m.content || '') + (evt.delta || '') }
                                    : m
                            )
                        );
                    } else if (evt.event === 'done') {
                        setMessages((prev) =>
                            prev.map((m) =>
                                m.id === assistantMsgId
                                    ? {
                                        ...m,
                                        isStreaming: false,
                                        toolsUsed: evt.toolsUsed || m.toolsUsed || []
                                    }
                                    : m
                            )
                        );
                        setIsStreaming(false);
                        setStreamingStatus('');
                    } else if (evt.event === 'error') {
                        const errMsg = evt.error || evt.message || 'Error occurred during generation.';
                        setError(errMsg);
                        setMessages((prev) =>
                            prev.map((m) =>
                                m.id === assistantMsgId
                                    ? {
                                        ...m,
                                        isStreaming: false,
                                        isError: true,
                                        content: m.content ? `${m.content}\n\n${errMsg}` : errMsg
                                    }
                                    : m
                            )
                        );
                        setIsStreaming(false);
                        setStreamingStatus('');
                    }
                },
                abortController.signal
            );
        } catch (err) {
            if (err.name === 'AbortError' && !timedOut) {
                setMessages((prev) =>
                    prev.map((m) =>
                        m.id === assistantMsgId
                            ? {
                                ...m,
                                isStreaming: false,
                                content: m.content || '(Generation stopped by user)'
                            }
                            : m
                    )
                );
            } else {
                console.error('Assistant streaming error:', err);
                const errMsg = timedOut
                    ? 'The AI assistant timed out waiting for a response. Please try again.'
                    : (err.message || 'Unable to communicate with the AI model. Please verify your connection.');
                setError(errMsg);
                setMessages((prev) =>
                    prev.map((m) =>
                        m.id === assistantMsgId
                            ? {
                                ...m,
                                isStreaming: false,
                                isError: true,
                                content: m.content ? `${m.content}\n\n${errMsg}` : errMsg
                            }
                            : m
                    )
                );
            }
        } finally {
            clearTimeout(timeoutId);
            setMessages((prev) =>
                prev.map((m) =>
                    m.id === assistantMsgId && m.isStreaming
                        ? {
                            ...m,
                            isStreaming: false,
                            content: m.content || (m.proposals?.length ? m.content : 'The assistant did not return a response. Please try again.')
                        }
                        : m
                )
            );
            setLoading(false);
            setIsStreaming(false);
            setStreamingStatus('');
            abortControllerRef.current = null;
            onComplete?.();
        }
    }, [input, isStreaming, loading, messages]);

    const stopGenerating = useCallback(() => {
        if (abortControllerRef.current) {
            abortControllerRef.current.abort();
            abortControllerRef.current = null;
        }
        setIsStreaming(false);
        setLoading(false);
        setStreamingStatus('');
    }, []);

    const clearChat = useCallback((onComplete) => {
        if (abortControllerRef.current) {
            abortControllerRef.current.abort();
            abortControllerRef.current = null;
        }
        setMessages([]);
        setError(null);
        setLoading(false);
        setIsStreaming(false);
        setStreamingStatus('');
        onComplete?.();
    }, []);

    const updateProposal = useCallback((messageId, updatedProposal) => {
        setMessages(previous => previous.map(message => message.id === messageId
            ? {
                ...message,
                proposals: (message.proposals || []).map(p => p.id === updatedProposal.id ? updatedProposal : p)
            }
            : message));
    }, []);

    const recordDraftReceipt = useCallback((messageId, proposalId, draft) => {
        setMessages(previous => previous.map(message => message.id === messageId
            ? {
                ...message,
                draftReceipts: [...(message.draftReceipts || []), draft],
                proposalReceipts: { ...(message.proposalReceipts || {}), [proposalId]: draft }
            }
            : message));
    }, []);

    const markProposalCancelled = useCallback((messageId, proposalId) => {
        setMessages(previous => previous.map(message => message.id === messageId
            ? {
                ...message,
                cancelledProposals: { ...(message.cancelledProposals || {}), [proposalId]: true }
            }
            : message));
    }, []);

    const updateSalesProposal = useCallback((messageId, updatedProposal) => {
        setMessages(previous => previous.map(message => message.id === messageId
            ? {
                ...message,
                salesOrderProposals: (message.salesOrderProposals || []).map(p => p.id === updatedProposal.id ? updatedProposal : p)
            }
            : message));
    }, []);

    const recordSalesDraftReceipt = useCallback((messageId, proposalId, draft) => {
        setMessages(previous => previous.map(message => message.id === messageId
            ? {
                ...message,
                salesDraftReceipts: [...(message.salesDraftReceipts || []), draft],
                salesProposalReceipts: { ...(message.salesProposalReceipts || {}), [proposalId]: draft }
            }
            : message));
    }, []);

    const markSalesProposalCancelled = useCallback((messageId, proposalId) => {
        setMessages(previous => previous.map(message => message.id === messageId
            ? {
                ...message,
                cancelledSalesProposals: { ...(message.cancelledSalesProposals || {}), [proposalId]: true }
            }
            : message));
    }, []);

    return (
        <AssistantContext.Provider value={{
            messages,
            input,
            setInput,
            loading,
            isStreaming,
            streamingStatus,
            suggestedPrompts,
            error,
            sendMessage,
            stopGenerating,
            clearChat,
            updateProposal,
            recordDraftReceipt,
            markProposalCancelled,
            updateSalesProposal,
            recordSalesDraftReceipt,
            markSalesProposalCancelled
        }}>
            {children}
        </AssistantContext.Provider>
    );
};

// eslint-disable-next-line react-refresh/only-export-components
export const useAssistant = () => {
    const context = useContext(AssistantContext);
    if (!context) {
        throw new Error('useAssistant must be used within an AssistantProvider');
    }
    return context;
};
